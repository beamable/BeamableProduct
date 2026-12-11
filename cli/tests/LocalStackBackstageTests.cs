using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using cli.Commands.LocalStack;
using cli.Services.LocalStack;
using NUnit.Framework;

namespace tests;

/// <summary>
/// Backstage runs in the stacks with a local backend, from its own checkout, and gets the stack's gateway, the gateway's
/// local key and its sign-in identity as process variables: nothing in its checkout is written.
/// </summary>
public class LocalStackBackstageTests
{
	private const string BackstageDir = @"C:\repos\BeamableBackstage";

	private static LocalStackConfig Catalogue(string backstageDir = BackstageDir) =>
		LocalStackTemplate.Create(new LocalStackTemplate.Options
		{
			apiDir = @"C:\repos\BeamableAPI",
			scalaDir = @"C:\repos\BeamableBackend",
			portalDir = @"C:\repos\portal",
			backstageDir = backstageDir,
		});

	private static LocalStackStep Step(LocalStackConfig config, string name) => config.steps.Single(s => s.name == name);

	private string _temp;

	[SetUp]
	public void SetUp()
	{
		_temp = Path.Combine(Path.GetTempPath(), "beam-backstage-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_temp);
	}

	[TearDown]
	public void TearDown()
	{
		try { Directory.Delete(_temp, true); } catch { /* best effort */ }
	}

	[Test]
	public void The_catalogue_installs_and_runs_Backstage_from_its_checkout()
	{
		var config = Catalogue();

		var deps = Step(config, LocalStackTemplate.BackstageDepsStepName);
		Assert.That(deps.build, Is.True);
		Assert.That(deps.workingDirectory, Is.EqualTo(BackstageDir));
		Assert.That(deps.arguments, Is.EqualTo("ci"), "installs the lockfile as committed, without rewriting it");
		Assert.That(deps.requiredOutput, Is.EqualTo(Path.Combine(BackstageDir, "node_modules")),
			"node_modules as the output installs on a fresh clone without :build");

		var run = Step(config, LocalStackTemplate.BackstageStepName);
		Assert.That(run.workingDirectory, Is.EqualTo(BackstageDir));
		Assert.That(run.arguments, Is.EqualTo("run dev -- --strictPort --port 5173"));
		Assert.That(run.port, Is.EqualTo(5173));
		Assert.That(run.readyWhenHttpOk, Is.EqualTo("http://localhost:5173/health"));
		Assert.That(config.repos.backstageDir, Is.EqualTo(BackstageDir));
	}

	[Test]
	public void Without_a_checkout_the_steps_hold_a_placeholder()
	{
		var run = Step(Catalogue(backstageDir: null), LocalStackTemplate.BackstageStepName);

		Assert.That(run.workingDirectory, Does.StartWith(LocalStackConfigIO.EditPlaceholder));
	}

	[Test]
	public void Both_steps_carry_the_backstage_tag()
	{
		var config = Catalogue();
		var stacks = LocalStackStacks.BuiltIn();

		Assert.That(stacks.TagsOf(Step(config, LocalStackTemplate.BackstageStepName)), Does.Contain(LocalStackTemplate.BackstageTag));
		Assert.That(stacks.TagsOf(Step(config, LocalStackTemplate.BackstageDepsStepName)), Does.Contain(LocalStackTemplate.BackstageTag));
		Assert.That(LocalStackStacks.KnownTags, Does.Contain(LocalStackTemplate.BackstageTag));
	}

	[TestCase("full", true)]
	[TestCase("csharp-portal", true)]
	[TestCase("backend", false)]
	[TestCase("portal-extensions", false)]
	[TestCase("remote", false)]
	public void Only_the_stacks_with_a_local_portal_run_Backstage(string stack, bool runs)
	{
		var names = LocalStackStacks.BuiltIn().Resolve(stack, Catalogue()).steps.Select(s => s.name).ToList();

		Assert.That(names.Contains(LocalStackTemplate.BackstageStepName), Is.EqualTo(runs));
		Assert.That(names.Contains(LocalStackTemplate.BackstageDepsStepName), Is.EqualTo(runs), "its build comes with it");
	}

	[Test]
	public void Its_build_is_its_dependencies_and_nothing_else()
	{
		var config = Catalogue();
		var builds = LocalStackControl.BuildsFor(Step(config, LocalStackTemplate.BackstageStepName), config.steps,
			LocalStackStacks.BuiltIn().TagsOf);

		Assert.That(builds.Select(b => b.name), Is.EqualTo(new[] { LocalStackTemplate.BackstageDepsStepName }));
	}

	[Test]
	public void A_moved_port_moves_its_argument_and_readiness()
	{
		var config = Catalogue();
		var steps = config.steps;

		LocalStackPorts.Apply(steps, config, new Dictionary<string, int> { [LocalStackTemplate.BackstageStepName] = 5174 });

		var run = Step(config, LocalStackTemplate.BackstageStepName);
		Assert.That(run.port, Is.EqualTo(5174));
		Assert.That(run.arguments, Is.EqualTo("run dev -- --strictPort --port 5174"));
		Assert.That(run.readyWhenHttpOk, Is.EqualTo("http://localhost:5174/health"));
	}

	[Test]
	public void The_api_key_comes_from_the_gateway_local_settings()
	{
		var settings = Path.Combine(_temp, BackstageEnvService.GatewaySettingsFile);
		Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
		File.WriteAllText(settings, "{\n  // local only\n  \"Backstage\": { \"ApiKey\": \"local-key\" },\n}\n");

		Assert.That(BackstageEnvService.ReadApiKey(_temp), Is.EqualTo("local-key"));
	}

	[Test]
	public void No_settings_or_no_key_reads_as_no_key()
	{
		Assert.That(BackstageEnvService.ReadApiKey(_temp), Is.Null, "no file");

		var settings = Path.Combine(_temp, BackstageEnvService.GatewaySettingsFile);
		Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
		File.WriteAllText(settings, "{ \"Backstage\": { \"ApiKey\": \"\" } }");
		Assert.That(BackstageEnvService.ReadApiKey(_temp), Is.Null, "empty key");

		File.WriteAllText(settings, "not json");
		Assert.That(BackstageEnvService.ReadApiKey(_temp), Is.Null, "unreadable file");

		Assert.That(BackstageEnvService.ReadApiKey(LocalStackConfigIO.EditPlaceholder + " path>"), Is.Null, "placeholder");
	}

	[Test]
	public void The_environment_turns_on_the_local_sign_in_and_leaves_out_what_is_missing()
	{
		var env = BackstageEnvService.Environment("http://localhost:8080/", "local-key", "dev@beamable.com");

		Assert.That(env, Is.EqualTo(new Dictionary<string, string>
		{
			[BackstageEnvService.LocalStackKey] = "true",
			[BackstageEnvService.GatewayKey] = "http://localhost:8080",
			[BackstageEnvService.ApiKeyKey] = "local-key",
			[BackstageEnvService.EmailKey] = "dev@beamable.com",
		}));

		var partial = BackstageEnvService.Environment("http://localhost:8080", null, " ");
		Assert.That(partial.Keys, Is.EquivalentTo(new[] { BackstageEnvService.LocalStackKey, BackstageEnvService.GatewayKey }));
	}

	[Test]
	public void Without_a_gateway_Backstage_gets_no_variables()
	{
		Assert.That(BackstageEnvService.Environment(null, "local-key", "dev@beamable.com"), Is.Empty);
	}

	[TestCase(true, "http://localhost:8080", "http://localhost:8080", "http://localhost:8080")]
	[TestCase(true, "http://127.0.0.1:9000", "http://localhost:8080", "http://127.0.0.1:9000", Description = "--host on this machine")]
	[TestCase(true, "http://192.168.0.12:8080", "http://localhost:8080", "http://localhost:8080", Description = "the lan target")]
	[TestCase(true, "http://192.168.0.12:8080", "http://192.168.0.12:8080", null)]
	[TestCase(false, "https://dev.api.beamable.com", "http://localhost:8080", null, Description = "a remote target")]
	public void The_gateway_is_this_machines_backend_at_a_loopback_address(bool runsLocal, string host, string settingsHost, string expected)
	{
		Assert.That(BackstageEnvService.Gateway(runsLocal, host, settingsHost), Is.EqualTo(expected));
	}

	[Test]
	public void Without_a_checkout_a_run_leaves_Backstage_out()
	{
		var stacks = LocalStackStacks.BuiltIn();
		var config = Catalogue();
		var steps = stacks.Resolve("full", config).steps;
		var before = steps.Count;

		Assert.That(BackstageEnvService.DropWithoutCheckout(steps, stacks.TagsOf, _temp), Is.False, "a checkout: nothing changes");
		Assert.That(steps.Count, Is.EqualTo(before));

		Assert.That(BackstageEnvService.DropWithoutCheckout(steps, stacks.TagsOf, Path.Combine(_temp, "missing")), Is.True);
		Assert.That(steps.Select(s => s.name), Has.None.EqualTo(LocalStackTemplate.BackstageStepName).And.None.EqualTo(LocalStackTemplate.BackstageDepsStepName));
		Assert.That(steps.Count, Is.EqualTo(before - 2), "only the Backstage steps");

		Assert.That(BackstageEnvService.DropWithoutCheckout(stacks.Resolve("backend", config).steps, stacks.TagsOf, null), Is.False, "a stack without it");
	}

	[Test]
	public void The_check_warns_without_a_checkout()
	{
		var check = LocalStackPreflight.CheckBackstage(Path.Combine(_temp, "missing"), _temp, "http://localhost:8080");

		Assert.That(check.ok, Is.True, "the rest of the stack runs");
		Assert.That(check.warning, Is.True);
		Assert.That(check.detail, Does.StartWith("not run").And.Contain(LocalStackCommand.BackstageRepoName));
	}

	[Test]
	public void The_check_warns_when_the_backend_is_not_on_this_machine()
	{
		var check = LocalStackPreflight.CheckBackstage(_temp, _temp, null);

		Assert.That((check.ok, check.warning), Is.EqualTo((true, true)));
		Assert.That(check.detail, Does.Contain("own settings"));
	}

	[Test]
	public void The_check_warns_when_the_sign_in_has_no_key()
	{
		var check = LocalStackPreflight.CheckBackstage(_temp, Path.Combine(_temp, "no-api"), "http://localhost:8080");

		Assert.That(check.ok, Is.True, "Backstage still starts");
		Assert.That(check.warning, Is.True);
		Assert.That(check.detail, Does.Contain("Backstage.ApiKey"));
	}

	[Test]
	public void The_settings_keep_the_checkout_as_a_path_variable()
	{
		var path = Path.Combine(_temp, "stack-settings.json");
		var backstage = Path.Combine(_temp, "BeamableBackstage");
		Directory.CreateDirectory(backstage);

		LocalStackConfigIO.Save(path, Catalogue(backstage));
		var loaded = LocalStackConfigIO.Load(path);

		Assert.That(loaded.paths, Does.ContainKey(LocalStackConfigIO.BackstagePathVar), "stored once, relative to the settings");
		Assert.That(Path.GetFullPath(loaded.repos.backstageDir), Is.EqualTo(Path.GetFullPath(backstage)));
		Assert.That(Step(loaded, LocalStackTemplate.BackstageStepName).workingDirectory,
			Is.EqualTo("${" + LocalStackConfigIO.BackstagePathVar + "}"), "the step refers to the variable");
	}
}
