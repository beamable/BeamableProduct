using System;
using System.IO;
using System.Linq;
using cli.Services.LocalStack;
using cli.Services.Web;
using NUnit.Framework;

namespace tests;

/// <summary>
/// Verifies that `beam local setup` (via <see cref="LocalStackTemplate.Create"/>) emits the build steps for
/// the components `beam local run` does not otherwise build — the C# gateway, the Scala services, and the
/// portal node deps — each immediately before its run step and marked build+waitForExit so `run` builds them
/// only when needed and `:build` always.
/// </summary>
public class LocalStackBuildStepTests
{
	// Built with Path.Combine rather than literals: WebProductDir() derives the BeamableProduct path with
	// Path.GetDirectoryName, which only understands the CURRENT platform's separator — a hard-coded Windows
	// path would silently collapse to "" (and then to an <EDIT: ...> placeholder) on macOS/Linux.
	private static readonly string Root = Path.Combine(Path.GetPathRoot(Path.GetTempPath()) ?? "/", "repos");
	private static readonly string ApiDir = Path.Combine(Root, "BeamableAPI");
	private static readonly string ScalaDir = Path.Combine(Root, "BeamableBackend");
	private static readonly string PortalDir = Path.Combine(Root, "portal");
	private static readonly string ProductDir = Path.Combine(Root, "BeamableProduct");
	private static readonly string WebRegistryDir = Path.Combine(ProductDir, "portal-localdev");

	private static LocalStackConfig CreateWithRepos() => LocalStackTemplate.Create(new LocalStackTemplate.Options
	{
		apiDir = ApiDir,
		scalaDir = ScalaDir,
		portalDir = PortalDir,
		scalaTools = new System.Collections.Generic.List<LocalStackTemplate.ScalaToolInfo>
		{
			new() { name = "gateway", mainClass = "com.beamable.gateway.App" },
			new() { name = "auth", mainClass = "com.beamable.auth.App" },
		},
	});

	private static LocalStackStep Step(LocalStackConfig c, string name) =>
		c.steps.FirstOrDefault(s => s.name == name);

	private static int IndexOf(LocalStackConfig c, string name) =>
		c.steps.FindIndex(s => s.name == name);

	[Test]
	public void Emits_three_build_steps_marked_build_and_waitForExit()
	{
		var config = CreateWithRepos();

		foreach (var name in new[] { "build: c# gateway", "build: scala", "build: portal deps" })
		{
			var step = Step(config, name);
			Assert.That(step, Is.Not.Null, $"missing {name}");
			Assert.That(step.build, Is.True, $"{name} must be a build step");
			Assert.That(step.waitForExit, Is.True, $"{name} must run to completion");
		}
	}

	[Test]
	public void Each_build_step_precedes_its_run_step()
	{
		var config = CreateWithRepos();

		Assert.That(IndexOf(config, "build: c# gateway"), Is.LessThan(IndexOf(config, "c# gateway")));
		Assert.That(IndexOf(config, "build: portal deps"), Is.LessThan(IndexOf(config, "portal frontend")));
		Assert.That(IndexOf(config, "build: scala"), Is.LessThan(IndexOf(config, "scala: gateway")));
	}

	/// <summary>
	/// The Vite dep-optimizer cache is dropped before the dev server starts, on EVERY run.
	///
	/// Vite's `browserHash` — the `?v=` on every optimized dep URL — comes from the lockfile and the Vite
	/// config, not from the chunk split. So a re-bundle re-chunks shared code while that hash stays put,
	/// and anything holding the old module graph asks for a `chunk-*.js` that no longer exists: the portal
	/// serves a blank page and "The file does not exist at .../deps/chunk-XXXX.js?v=YYYY". Starting each
	/// run from an empty cache is what stops it arising.
	/// </summary>
	[Test]
	public void Vite_cache_is_cleared_before_the_portal_dev_server_starts()
	{
		var config = CreateWithRepos();
		var step = Step(config, LocalStackTemplate.ViteCacheStepName);

		Assert.That(IndexOf(config, LocalStackTemplate.ViteCacheStepName),
			Is.LessThan(IndexOf(config, "portal frontend")),
			"clearing after the dev server has started would leave it serving the stale graph it booted with");

		// NOT a build step: `--build` is occasional, and this has to happen every time node_modules may
		// have moved under the optimizer (a fresh `npm install`, or local web package builds installed into extensions).
		Assert.That(step.build, Is.False, "must run on every up, not just --build");
		Assert.That(step.waitForExit, Is.True, "the dev server must not start against a half-deleted cache");
		Assert.That(step.shell, Is.True);
		Assert.That(step.arguments, Does.Contain(".vite"));

		// UNCONDITIONAL. Skipping the clear when Vite's own invalidation inputs (installed-tree lockfile,
		// resolved config) look unchanged was tried, and it brought the blank page back within one run: a
		// self-consistent cache on disk says nothing about the module graph a BROWSER is still holding, and
		// keeping the cache keeps `browserHash`, so that stale graph is never retired. Only a full delete
		// forces the re-optimize whose fresh timestamp moves the hash. Do not re-add a staleness guard.
		Assert.That(step.arguments, Does.Not.Contain("_metadata.json"),
			"a staleness guard here keeps a cache whose browserHash a stale browser graph still matches");

		// Addressable by `--skip` / `--only`, and not swept up by `init --update-services`, which owns only
		// the microservice/extension/group prefixes.
		Assert.That(LocalStackTemplate.IsWebStep(LocalStackTemplate.ViteCacheStepName), Is.False);
		Assert.That(LocalStackTemplate.ViteCacheStepName,
			Does.Not.StartWith(LocalStackTemplate.MicroservicePrefix)
				.And.Not.StartWith(LocalStackTemplate.ExtensionPrefix)
				.And.Not.StartWith(LocalStackTemplate.GroupPrefix));
	}

	[Test]
	public void Gateway_build_runs_dotnet_build_in_the_api_repo()
	{
		var step = Step(CreateWithRepos(), "build: c# gateway");

		// The command is a token so a toolchain-provisioned SDK wins when there is one. It must still resolve to
		// plain `dotnet` on a machine that never ran `beam local setup` — the manifest has to work either way.
		Assert.That(step.command, Is.EqualTo(LocalStackTemplate.DotnetToken));
		Assert.That(LocalStackConfigIO.Substitute(step.command, new LocalStackConfig()),
			Is.EqualTo(OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
		Assert.That(step.arguments, Does.Contain("build BeamableGateway"));
		Assert.That(step.workingDirectory, Is.EqualTo(ApiDir));
	}

	[Test]
	public void Scala_build_packages_selected_modules_with_java_home()
	{
		var step = Step(CreateWithRepos(), "build: scala");

		Assert.That(step.command, Is.EqualTo(LocalStackTemplate.MavenToken));
		Assert.That(LocalStackConfigIO.Substitute(step.command, new LocalStackConfig()),
			Is.EqualTo(OperatingSystem.IsWindows() ? "mvn.cmd" : "mvn"));
		// `install`, not just `package`: the per-service launcher runs `dependency:build-classpath`, which resolves
		// com.kickstand:core as a Maven ARTIFACT, so core must land in ~/.m2. A package-only build leaves it in
		// core/target and every service launch then fails to resolve it from the remote nexus. This also matches
		// BeamableBackend's own README ("Build the project by running `mvn install`").
		Assert.That(step.arguments, Does.Contain("install"));
		Assert.That(step.arguments, Does.Contain("tools/gateway"));
		Assert.That(step.arguments, Does.Contain("tools/auth"));
		Assert.That(step.arguments, Does.Contain("-am"));
		Assert.That(step.workingDirectory, Is.EqualTo(ScalaDir));
		Assert.That(step.environment.TryGetValue("JAVA_HOME", out var jh) && jh == "${java}", Is.True,
			"scala build must run under the Java 8 home substituted by `up`");
	}

	/// <summary>
	/// Writes a throwaway Scala repo whose root pom registers <paramref name="rootModules"/> and whose
	/// tools aggregator registers <paramref name="toolModules"/>, so the reactor-module readers have real
	/// poms to parse. Only the two aggregator poms matter — nothing is built.
	/// </summary>
	private static string WriteFakeScalaRepo(string[] rootModules, string[] toolModules)
	{
		var dir = Path.Combine(Path.GetTempPath(), "beam-scala-repo-" + Guid.NewGuid().ToString("N")[..8]);
		Directory.CreateDirectory(Path.Combine(dir, "tools"));

		string Pom(string[] modules) =>
			"<project><modules>"
			+ string.Join("", modules.Select(m => $"\n        <module>{m}</module>"))
			+ "\n    </modules></project>\n";

		if (rootModules != null)
		{
			File.WriteAllText(Path.Combine(dir, "pom.xml"), Pom(rootModules));
		}

		File.WriteAllText(Path.Combine(dir, "tools", "pom.xml"), Pom(toolModules));
		return dir;
	}

	private static LocalStackConfig CreateWithScalaRepo(string scalaDir) =>
		LocalStackTemplate.Create(new LocalStackTemplate.Options
		{
			apiDir = ApiDir,
			scalaDir = scalaDir,
			portalDir = PortalDir,
			scalaTools = new System.Collections.Generic.List<LocalStackTemplate.ScalaToolInfo>
			{
				new() { name = "gateway", mainClass = "com.beamable.gateway.App" },
				new() { name = "auth", mainClass = "com.beamable.auth.App" },
			},
		});

	/// <summary>
	/// `core` must be built explicitly rather than left to `-am`: every Scala launch script prepends
	/// `core/target/classes` to the classpath (it holds rendered config resources the ~/.m2 jar lacks), but
	/// `-am` only pulls core into the reactor when a selected tool declares a direct dependency on it.
	/// </summary>
	[Test]
	public void Scala_build_includes_core_when_the_root_pom_registers_it()
	{
		var repo = WriteFakeScalaRepo(new[] { "core", "tools", "rest" }, new[] { "gateway", "auth" });
		try
		{
			var step = Step(CreateWithScalaRepo(repo), "build: scala");

			Assert.That(step.arguments, Does.Contain("-pl core,"));
			Assert.That(step.arguments, Does.Contain("tools/gateway"));
			Assert.That(step.arguments, Does.Contain("tools/auth"));
			Assert.That(step.arguments, Does.Contain("-am"));
			Assert.That(step.arguments, Does.Contain("clean"));
			// One `core` entry only — a repeated -pl module is at best noise and at worst a broken selector.
			Assert.That(step.arguments.Split(',').Count(m => m.Trim().EndsWith("core")), Is.EqualTo(1));
			// A cold clean build of core + the tools can outrun the old 900s.
			Assert.That(step.readyTimeoutSeconds, Is.EqualTo(1800));
		}
		finally
		{
			Directory.Delete(repo, recursive: true);
		}
	}

	/// <summary>
	/// The safe fallback: an unregistered `-pl` entry fails the ENTIRE reactor build and rolls the stack back,
	/// so a root pom we cannot read must leave `core` out rather than guess it in.
	/// </summary>
	[Test]
	public void Scala_build_omits_core_when_the_root_pom_does_not_register_it()
	{
		var repo = WriteFakeScalaRepo(rootModules: null, toolModules: new[] { "gateway", "auth" });
		try
		{
			var step = Step(CreateWithScalaRepo(repo), "build: scala");

			Assert.That(step.arguments, Does.Not.Contain("-pl core"));
			Assert.That(step.arguments, Does.Contain("tools/gateway"));
		}
		finally
		{
			Directory.Delete(repo, recursive: true);
		}
	}

	[Test]
	public void Portal_build_runs_npm_install_in_the_portal_repo()
	{
		var step = Step(CreateWithRepos(), "build: portal deps");

		Assert.That(step.command, Is.EqualTo(LocalStackTemplate.NpmToken));
		Assert.That(LocalStackConfigIO.Substitute(step.command, new LocalStackConfig()),
			Is.EqualTo(OperatingSystem.IsWindows() ? "npm.cmd" : "npm"));
		Assert.That(step.arguments, Is.EqualTo("install"));
		Assert.That(step.workingDirectory, Is.EqualTo(PortalDir));
	}

	private static LocalStackConfig CreateWithWebRegistry() => LocalStackTemplate.Create(new LocalStackTemplate.Options
	{
		apiDir = ApiDir,
		scalaDir = ScalaDir,
		portalDir = PortalDir,
		includeWebRegistry = true,
		webRegistryDir = WebRegistryDir,
		extensions = new System.Collections.Generic.List<string> { "my-ext" },
		scalaTools = new System.Collections.Generic.List<LocalStackTemplate.ScalaToolInfo>
		{
			new() { name = "gateway", mainClass = "com.beamable.gateway.App" },
			new() { name = "auth", mainClass = "com.beamable.auth.App" },
		},
	});

	[Test]
	public void Web_steps_are_omitted_unless_the_web_registry_is_included()
	{
		var config = CreateWithRepos();

		foreach (var name in new[]
			{
				LocalStackTemplate.WebRegistryStepName, LocalStackTemplate.WebBuildStepName, LocalStackTemplate.WebPublishStepName,
				LocalStackTemplate.WebInstallStepName, LocalStackTemplate.WebWatchStepName
			})
		{
			Assert.That(Step(config, name), Is.Null, $"{name} must not be emitted by default");
		}
	}

	/// <summary>
	/// Each web package step runs a hidden `beam local web` action from the portal workspace, and gets the product and
	/// workspace folders as environment variables: the runner splits arguments on spaces. All but the watch finish.
	/// </summary>
	[Test]
	public void Web_package_steps_are_beam_actions_with_their_folders_in_the_environment()
	{
		var config = CreateWithWebRegistry();

		foreach (var (name, action) in new[]
			{
				(LocalStackTemplate.WebBuildStepName, "build"), (LocalStackTemplate.WebPublishStepName, "publish"),
				(LocalStackTemplate.WebInstallStepName, "install"), (LocalStackTemplate.WebWatchStepName, "watch")
			})
		{
			var step = Step(config, name);
			Assert.That(step, Is.Not.Null, $"missing {name}");
			Assert.That((step.beam, step.build, step.arguments), Is.EqualTo((true, false, $"local web {action} --pretty")), name);
			Assert.That(step.waitForExit, Is.EqualTo(name != LocalStackTemplate.WebWatchStepName), name);
			Assert.That(step.workingDirectory, Is.EqualTo("${PortalPath}"), name);
			Assert.That(step.environment[WebPackagesService.ProductDirVariable], Is.EqualTo("${BeamProductPath}"), name);
			Assert.That(step.environment[WebPackagesService.WorkspaceVariable], Is.EqualTo("${PortalPath}"), name);
		}
	}

	[Test]
	public void Web_steps_are_ordered_after_scala_and_before_the_extensions_that_consume_them()
	{
		var config = CreateWithWebRegistry();

		// After the Scala services: `beam local run` logs in before its first beam step, and that login
		// authenticates through the Scala auth service.
		Assert.That(IndexOf(config, "scala: auth"),
			Is.LessThan(IndexOf(config, LocalStackTemplate.WebPublishStepName)));

		// Build, publish, point the extensions at it, then run the extension.
		Assert.That(IndexOf(config, LocalStackTemplate.WebBuildStepName),
			Is.LessThan(IndexOf(config, LocalStackTemplate.WebPublishStepName)));
		Assert.That(IndexOf(config, LocalStackTemplate.WebPublishStepName),
			Is.LessThan(IndexOf(config, LocalStackTemplate.WebInstallStepName)));
		Assert.That(IndexOf(config, LocalStackTemplate.WebInstallStepName),
			Is.LessThan(IndexOf(config, "portal extension: my-ext")));

		// The registry itself comes up first of all.
		Assert.That(IndexOf(config, LocalStackTemplate.WebRegistryStepName), Is.EqualTo(0));
	}

	[Test]
	public void Run_steps_are_not_marked_build()
	{
		var config = CreateWithRepos();

		foreach (var name in new[] { "c# gateway", "portal frontend", "scala: gateway" })
			Assert.That(Step(config, name).build, Is.False, $"{name} must not be a build step");
	}

	/// <summary>
	/// The backend workers are as load-bearing as the gateway, and their absence is silent: without the
	/// worker runtime a send stages and never delivers, a journey publishes and then never enrolls, advances
	/// or sends, and a segment ruled on a clock-derived attribute gains members and never loses them — each
	/// noticed only by its symptom, a journey sitting in Launching forever, an `active-today` count that only
	/// ever grew — hence the guard.
	/// </summary>
	[Test]
	public void Emits_the_backend_worker_runtimes_with_their_own_ports()
	{
		var config = CreateWithRepos();

		foreach (var (buildName, runName, binary) in new[]
		{
			("build: c# worker runtime", "c# worker", "BeamableWorkerRuntime"),
			("build: c# analytics loader", "c# analytics loader", "BeamableAnalyticsLoader"),
			("build: c# bundle runtime", "c# bundle runtime", "BeamableBundleRuntime"),
			("build: c# dataset runtime", "c# dataset runtime", "BeamableDatasetRuntime"),
		})
		{
			var build = Step(config, buildName);
			Assert.That(build, Is.Not.Null, $"missing {buildName}");
			Assert.That(build.build, Is.True, $"{buildName} must be a build step");
			Assert.That(build.arguments, Does.Contain(binary));

			var run = Step(config, runName);
			Assert.That(run, Is.Not.Null, $"missing {runName}");
			Assert.That(run.build, Is.False, $"{runName} must not be a build step");
			Assert.That(run.command, Does.Contain(binary));
			Assert.That(run.environment["ASPNETCORE_ENVIRONMENT"], Is.EqualTo("Local"));
			Assert.That(run.readyWhenHttp200, Does.EndWith("/health"));
			Assert.That(IndexOf(config, buildName), Is.LessThan(IndexOf(config, runName)));
		}

		// The .NET hosts share the machine, so each must bind a port of its own. The gateway takes the
		// ASPNETCORE_URLS default, so it has no entry — stand in a sentinel to keep the comparison honest.
		// This is the assertion that catches a future port collision, which otherwise surfaces as whichever
		// host started second silently failing to bind.
		var ports = new[]
		{
			"c# gateway", "c# worker", "c# analytics loader",
			"c# bundle runtime", "c# dataset runtime"
		}
			.Select(n => Step(config, n))
			.Select(s => s.environment.TryGetValue("ASPNETCORE_URLS", out var url) ? url : "gateway-default")
			.ToArray();
		Assert.That(ports, Is.Unique);

		// The worker joins the actor cluster, so the docker step bringing up Mongo + ActiveMQ runs first.
		Assert.That(IndexOf(config, "docker: api deps + caddy"),
			Is.LessThan(IndexOf(config, "c# worker")));
		Assert.That(Step(config, "c# journey runtime"), Is.Null);
	}

	/// <summary>
	/// The local stack runs the worker as every deployed environment does: one process per entry of the worker's
	/// service list, in its order, all from one build, each naming its entry and the entry's service in telemetry.
	/// </summary>
	[Test]
	public void Emits_one_worker_process_per_service_list_entry_from_one_build()
	{
		var apiDir = Path.Combine(Path.GetTempPath(), "beam-local-worker-api-" + Guid.NewGuid().ToString("N"));
		try
		{
			var worker = Path.Combine(apiDir, "BeamableWorkerRuntime");
			Directory.CreateDirectory(worker);
			File.WriteAllText(Path.Combine(worker, "BeamableWorkerRuntime.csproj"), "<Project />");
			File.WriteAllText(Path.Combine(worker, "services.json"),
				"[{\"name\":\"worker\",\"modules\":[\"journey\"]},{\"name\":\"worker-federation\",\"modules\":[\"rail-delivery\"]}]");
			var config = LocalStackTemplate.Create(new LocalStackTemplate.Options { apiDir = apiDir, scalaDir = ScalaDir, portalDir = PortalDir });

			Assert.That(config.steps.Count(s => s.build && s.arguments.Contains("BeamableWorkerRuntime")), Is.EqualTo(1));
			Assert.That(config.steps.Count(s => !s.build && (s.command?.Contains("BeamableWorkerRuntime") ?? false)), Is.EqualTo(2));
			foreach (var (service, port) in new[] { ("worker", 5045), ("worker-federation", 5030) })
			{
				var run = Step(config, $"c# {service}");
				Assert.That(run.port, Is.EqualTo(port));
				Assert.That(run.environment["Worker__Service"], Is.EqualTo(service));
				Assert.That(run.environment["DD_SERVICE"], Is.EqualTo(service));
				Assert.That(run.environment["Serilog__WriteTo__0__Args__resourceAttributes__service.name"], Is.EqualTo(service));
			}
		}
		finally
		{
			Directory.Delete(apiDir, recursive: true);
		}
	}

	/// <summary>
	/// A checkout whose worker list has the analytics, stats, datasets and bundles entries runs them as worker
	/// processes on the ports of the programs they replaced, and none of those programs, even while their projects
	/// are still on disk: both would bind the same ports and consume the same queues.
	/// </summary>
	[Test]
	public void Emits_the_module_entries_instead_of_the_programs_they_replaced()
	{
		var apiDir = Path.Combine(Path.GetTempPath(), "beam-local-modules-api-" + Guid.NewGuid().ToString("N"));
		try
		{
			foreach (var project in new[] { "BeamableWorkerRuntime", "BeamableAnalyticsLoader", "BeamableDatasetRuntime", "BeamableBundleRuntime" })
			{
				Directory.CreateDirectory(Path.Combine(apiDir, project));
				File.WriteAllText(Path.Combine(apiDir, project, project + ".csproj"), "<Project />");
			}
			File.WriteAllText(Path.Combine(apiDir, "BeamableWorkerRuntime", "services.json"),
				"[{\"name\":\"worker\",\"modules\":[\"journey\"]},{\"name\":\"worker-federation\",\"modules\":[\"rail-delivery\"]}," +
				"{\"name\":\"worker-analytics\",\"modules\":[\"analytics\"]},{\"name\":\"worker-stats\",\"modules\":[\"stats\"]}," +
				"{\"name\":\"worker-datasets\",\"modules\":[\"datasets\"]},{\"name\":\"worker-bundles\",\"modules\":[\"bundles\"]}]");
			var config = LocalStackTemplate.Create(new LocalStackTemplate.Options { apiDir = apiDir, scalaDir = ScalaDir, portalDir = PortalDir });

			foreach (var (service, port) in new[]
			{
				("worker", 5045), ("worker-federation", 5030), ("worker-analytics", 5020), ("worker-stats", 5070),
				("worker-datasets", 5065), ("worker-bundles", 5060)
			})
			{
				var run = Step(config, $"c# {service}");
				Assert.That(run, Is.Not.Null, $"missing c# {service}");
				Assert.That(run.port, Is.EqualTo(port), service);
				Assert.That(run.environment["Worker__Service"], Is.EqualTo(service));
			}

			foreach (var old in new[] { "c# analytics loader", "c# dataset runtime", "c# bundle runtime" })
			{
				Assert.That(Step(config, old), Is.Null, old);
				Assert.That(Step(config, "build: " + old), Is.Null, "build: " + old);
			}

			Assert.That(config.steps.Where(s => s.port > 0 && (s.workingDirectory?.StartsWith(apiDir) ?? false)).Select(s => s.port), Is.Unique);
		}
		finally
		{
			Directory.Delete(apiDir, recursive: true);
		}
	}

	/// <summary>A checkout whose worker has no service list runs it as one process, with no service named.</summary>
	[Test]
	public void Emits_one_worker_process_without_a_service_list()
	{
		var run = Step(CreateWithRepos(), "c# worker");

		Assert.That(run.environment.ContainsKey("Worker__Service"), Is.False);
		Assert.That(run.environment["DD_SERVICE"], Is.EqualTo("worker"));
	}

	/// <summary>
	/// A BeamableAPI checkout from before the worker runtime has the three runtimes it replaced, and the
	/// manifest must start those: the worker step would build a project that is not there.
	/// </summary>
	[Test]
	public void Emits_the_three_runtimes_on_a_checkout_from_before_the_worker()
	{
		var apiDir = Path.Combine(Path.GetTempPath(), "beam-local-old-api-" + Guid.NewGuid().ToString("N"));
		try
		{
			foreach (var project in new[] { "BeamableJourneyRuntime", "BeamableMessageRailRuntime", "BeamableSegmentationRuntime" })
			{
				Directory.CreateDirectory(Path.Combine(apiDir, project));
				File.WriteAllText(Path.Combine(apiDir, project, project + ".csproj"), "<Project />");
			}
			var config = LocalStackTemplate.Create(new LocalStackTemplate.Options { apiDir = apiDir, scalaDir = ScalaDir, portalDir = PortalDir });

			Assert.That(Step(config, "c# worker"), Is.Null);
			Assert.That(Step(config, "build: c# worker runtime"), Is.Null);
			Assert.That(Step(config, "c# message rail runtime").port, Is.EqualTo(5030));
			Assert.That(Step(config, "c# journey runtime").port, Is.EqualTo(5045));
			Assert.That(Step(config, "c# segmentation runtime").port, Is.EqualTo(5055));
			Assert.That(Step(config, "build: c# journey runtime").arguments, Does.Contain("BeamableJourneyRuntime"));

			// The worker project once added wins, even with the old folders still on disk.
			var worker = Path.Combine(apiDir, "BeamableWorkerRuntime");
			Directory.CreateDirectory(worker);
			File.WriteAllText(Path.Combine(worker, "BeamableWorkerRuntime.csproj"), "<Project />");
			config = LocalStackTemplate.Create(new LocalStackTemplate.Options { apiDir = apiDir, scalaDir = ScalaDir, portalDir = PortalDir });
			Assert.That(Step(config, "c# worker"), Is.Not.Null);
			Assert.That(Step(config, "c# journey runtime"), Is.Null);
		}
		finally
		{
			Directory.Delete(apiDir, recursive: true);
		}
	}

	/// <summary>The .NET hosts, as (build step, run step, project) — the set that must stay in lockstep.</summary>
	private static readonly (string build, string run, string project)[] DotnetHosts =
	{
		("build: c# gateway", "c# gateway", "BeamableGateway"),
		("build: c# worker runtime", "c# worker", "BeamableWorkerRuntime"),
		("build: c# analytics loader", "c# analytics loader", "BeamableAnalyticsLoader"),
		("build: c# bundle runtime", "c# bundle runtime", "BeamableBundleRuntime"),
		("build: c# dataset runtime", "c# dataset runtime", "BeamableDatasetRuntime"),
	};

	/// <summary>
	/// Each .NET host's build step must declare the binary it produces, because that is what lets `beam local
	/// up` build it when it is missing instead of launching a nonexistent executable, retrying it, and then
	/// reporting the stack as up minus that service.
	/// </summary>
	[Test]
	public void Dotnet_host_build_steps_declare_the_binary_they_produce()
	{
		var config = CreateWithRepos();

		foreach (var (buildName, _, project) in DotnetHosts)
		{
			var build = Step(config, buildName);
			Assert.That(build.requiredOutput, Is.Not.Null.And.Not.Empty, $"{buildName} must declare its output");
			Assert.That(build.requiredOutput, Does.Contain(Path.Combine("bin", "Debug", "net10.0")),
				$"{buildName} output must be the Debug build output folder");
			Assert.That(Path.GetFileName(build.requiredOutput),
				Is.EqualTo(OperatingSystem.IsWindows() ? project + ".exe" : project),
				$"{buildName} output must be the apphost `dotnet build` actually produces on this OS");
		}
	}

	/// <summary>
	/// The anti-drift guard: the declared output and the binary the run step launches are the same file. They
	/// come from one helper for exactly this reason — a build step that "succeeds" while pointing somewhere
	/// else would let `up` skip the build and then fail to launch.
	/// </summary>
	[Test]
	public void Declared_build_output_is_the_binary_the_run_step_launches()
	{
		var config = CreateWithRepos();

		foreach (var (buildName, runName, _) in DotnetHosts)
		{
			var run = Step(config, runName);
			var launched = Path.Combine(run.workingDirectory, run.command.TrimStart('.', '/', '\\'));
			Assert.That(Step(config, buildName).requiredOutput, Is.EqualTo(launched),
				$"{buildName} must declare exactly the binary '{runName}' launches");
		}
	}

	/// <summary>
	/// Steps whose build is slow and whose absence fails loudly on its own declare no output, so the
	/// self-healing "its output is missing, build it anyway" path never reaches them — a surprise multi-minute
	/// `mvn clean package` on a plain `up` is worse than an error. The two web steps also declare no output,
	/// which is why `up` needs its own default to run them (see LocalStackWebRegistryStepTests).
	///
	/// The Scala step still declares no <c>requiredOutput</c>, but it is not unconditional any more either: it
	/// carries <c>scalaModules</c>, so `up` builds the reactor when a module has NEVER been compiled. That is a
	/// different trigger from "the output is stale" — it only fires when running would otherwise launch a
	/// service with no classes.
	/// </summary>
	[Test]
	public void Slow_build_steps_declare_no_output_so_they_stay_build_only()
	{
		var config = CreateWithWebRegistry();

		// `build: portal deps` is deliberately NOT in this list any more. It declares node_modules as its output
		// so a fresh clone installs them without --build: npm install is a ~minute, it fires only when they are
		// absent (so once), and without it the Vite step dies with `Cannot find package 'vite'` — a stack that
		// cannot run at all is worse than a short, one-time install.
		foreach (var name in new[] { "build: scala" })
		{
			Assert.That(Step(config, name).requiredOutput, Is.Null.Or.Empty,
				$"{name} must not opt into building without --build");
		}
	}

	private static LocalStackConfig EmptyConfig() => new LocalStackConfig();

	[Test]
	public void Build_output_missing_is_true_only_for_a_build_step_with_an_absent_declared_output()
	{
		var dir = TestContext.CurrentContext.TestDirectory;
		var present = Path.Combine(dir, "beam-required-output-probe.txt");
		File.WriteAllText(present, "built");

		var absent = new LocalStackStep { build = true, requiredOutput = Path.Combine(dir, "does-not-exist.bin") };
		Assert.That(LocalStackConfigIO.BuildOutputMissing(absent, EmptyConfig()), Is.True);

		var built = new LocalStackStep { build = true, requiredOutput = present };
		Assert.That(LocalStackConfigIO.BuildOutputMissing(built, EmptyConfig()), Is.False);

		// A directory counts as produced too (e.g. node_modules), not just a file.
		var builtDir = new LocalStackStep { build = true, requiredOutput = dir };
		Assert.That(LocalStackConfigIO.BuildOutputMissing(builtDir, EmptyConfig()), Is.False);

		// No declaration = today's behavior: --build only.
		Assert.That(LocalStackConfigIO.BuildOutputMissing(new LocalStackStep { build = true }, EmptyConfig()), Is.False);

		// Never applies to a run step, which is not gated on --build in the first place.
		var runStep = new LocalStackStep { build = false, requiredOutput = Path.Combine(dir, "does-not-exist.bin") };
		Assert.That(LocalStackConfigIO.BuildOutputMissing(runStep, EmptyConfig()), Is.False);
	}

	[Test]
	public void Relative_build_output_resolves_against_the_working_directory()
	{
		var dir = TestContext.CurrentContext.TestDirectory;
		var name = "beam-relative-output-probe.txt";
		File.WriteAllText(Path.Combine(dir, name), "built");

		var step = new LocalStackStep { build = true, workingDirectory = dir, requiredOutput = name };
		Assert.That(LocalStackConfigIO.ResolveRequiredOutput(step, EmptyConfig()),
			Is.EqualTo(Path.Combine(dir, name)));
		Assert.That(LocalStackConfigIO.BuildOutputMissing(step, EmptyConfig()), Is.False);
	}

	/// <summary>
	/// An unedited `&lt;EDIT: absolute path to ...&gt;` placeholder must not be read as "the output is missing,
	/// go build it" — the manifest is simply not filled in yet.
	/// </summary>
	[Test]
	public void Placeholder_paths_do_not_trigger_a_build()
	{
		var config = LocalStackTemplate.Create(new LocalStackTemplate.Options());

		foreach (var (buildName, _, _) in DotnetHosts)
		{
			var step = Step(config, buildName);
			Assert.That(step.requiredOutput, Does.Contain("<EDIT:"),
				"an unset api dir must still produce the placeholder");
			Assert.That(LocalStackConfigIO.BuildOutputMissing(step, config), Is.False,
				$"{buildName} must not auto-build off a placeholder path");
		}
	}
	[Test]
	public void An_interrupted_build_builds_again_from_a_clean_output()
	{
		var dir = Path.Combine(Path.GetTempPath(), "beam-interrupted-" + Path.GetRandomFileName());
		var output = Path.Combine(dir, "node_modules");
		Directory.CreateDirectory(Path.Combine(output, "half-extracted"));
		try
		{
			var step = new LocalStackStep { name = "build: portal deps", build = true, workingDirectory = dir, requiredOutput = "node_modules" };
			var state = new LocalStackBuildState();
			LocalStackBuilds.RecordInterrupted(step, state, Path.Combine(dir, LocalStackBuilds.FileName));

			Assert.That(LocalStackBuilds.WhyBuild(step, EmptyConfig(), LocalStackBuilds.Load(Path.Combine(dir, LocalStackBuilds.FileName))),
				Is.EqualTo("stopped mid-way last time"));
			LocalStackBuilds.ClearInterruptedOutput(step, EmptyConfig());
			Assert.That(Directory.Exists(output), Is.False);
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}
}
