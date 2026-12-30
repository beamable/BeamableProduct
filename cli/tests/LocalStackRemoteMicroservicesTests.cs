using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using cli;
using cli.Commands.LocalStack;
using cli.Services.LocalStack;
using NUnit.Framework;

namespace tests;

/// <summary>
/// <c>beam local run &lt;stack&gt;:remote-ms</c> (see <see cref="RemoteMicroservices"/>): the variant, the developer's
/// name, the changes to this run's steps, and the tunnel step's script.
/// </summary>
public class LocalStackRemoteMicroservicesTests
{
	/// <summary>The settings <c>beam local setup</c> writes, with the tunnel step <c>run</c> adds to them.</summary>
	private static LocalStackConfig TemplateConfig(string apiDir = "/repos/BeamableAPI")
	{
		var config = LocalStackTemplate.Create(new LocalStackTemplate.Options
		{
			apiDir = apiDir,
			scalaDir = "/repos/BeamableBackend",
			portalDir = "/repos/portal",
		});
		RemoteMicroservices.AddTunnelStep(config.steps);
		return config;
	}

	private static LocalStackStep Step(LocalStackConfig config, string name) => config.steps.Single(s => s.name == name);

	private const string RoleArn = "arn:aws:iam::123456789012:role/example-tunnel-user";
	private const string ParameterArn = "arn:aws:ssm:us-west-2:123456789012:parameter/example/settings";

	/// <summary>The shape the infrastructure's settings parameter has, with placeholder values.</summary>
	private const string ParameterJson = @"{
		""region"": ""us-west-2"",
		""domain"": ""ms.example.com"",
		""tunnel"": { ""instanceName"": ""example-tunnel"", ""sshDocument"": ""example-ssh"", ""user"": ""tunnel"" },
		""beamo"": {
			""Subnets"": [""subnet-a"", ""subnet-b""],
			""ShouldAssignPublicIp"": false,
			""TaskRoleArn"": ""arn:aws:iam::123456789012:role/example-task"",
			""DockerRegistrySecretArn"": ""arn:aws:secretsmanager:us-west-2:123456789012:secret:example/registry-AbCdEf"",
			""WebsocketUri"": ""wss://not-this/socket""
		}
	}";

	private static RemoteMsSettings Settings(string name, string json = ParameterJson)
	{
		var (settings, problem) = RemoteMsSettings.Parse(json, RoleArn, name);
		Assert.That(problem, Is.Null);
		return settings;
	}

	[TestCase("arn:aws:sts::123456789012:assumed-role/AWSReservedSSO_Developer_0123/jane@example.com", "jane")]
	[TestCase("arn:aws:iam::123456789012:user/jane-cli", "jane-cli")]
	[TestCase("arn:aws:sts::1:assumed-role/AWSReservedSSO_Developer_0123/Jane.Doe@example.com", "jane-doe")]
	[TestCase("arn:aws:iam::1:user/_svc_", "svc")]
	[TestCase(null, null)]
	[TestCase("arn:aws:iam::1:user/___", null)]
	public void DeriveName_TurnsTheCallerArnIntoADnsLabel(string arn, string expected)
	{
		Assert.That(RemoteMicroservices.DeriveName(arn), Is.EqualTo(expected));
	}

	[Test]
	public void DeriveName_TruncatesSoTheRegistryNameStillFitsOneLabel()
	{
		var name = RemoteMicroservices.DeriveName("arn:aws:iam::1:user/" + new string('a', 80));

		Assert.That(RemoteMicroservices.ValidateName(name), Is.Null);
		// <dev>-clickhouse is the longest of the developer's names.
		Assert.That(Settings(name).ClickHouseHost.Split('.')[0].Length, Is.EqualTo(63));
	}

	[TestCase("justin", true)]
	[TestCase("jane-cli", true)]
	[TestCase("", false)]
	[TestCase("-justin", false)]
	[TestCase("justin-", false)]
	[TestCase("Justin", false)]
	[TestCase("jus_tin", false)]
	[TestCase("bob-registry", false)] // would collide with bob's registry name
	[TestCase("bob-clickhouse", false)] // would collide with bob's ClickHouse name
	public void ValidateName(string name, bool valid)
	{
		Assert.That(RemoteMicroservices.ValidateName(name) == null, Is.EqualTo(valid));
	}

	[Test]
	public void RemoteMsVariant_AddsTheTunnelAfterTheStacksOwnSteps()
	{
		var config = TemplateConfig();

		var steps = LocalStackStacks.BuiltIn().Resolve("full:remote-ms", config).steps;

		Assert.That(steps.Last().name, Is.EqualTo(RemoteMicroservices.TunnelStepName));
		Assert.That(RemoteMicroservices.Runs(steps), Is.True);
		Assert.That(RemoteMicroservices.Runs(LocalStackStacks.BuiltIn().Resolve("full", config).steps), Is.False,
			"only the variant turns it on");
	}

	[Test]
	public void AddTunnelStep_OnlyWhereTheBackendsDockerStepIs()
	{
		var steps = new List<LocalStackStep> { new LocalStackStep { name = "portal" } };

		RemoteMicroservices.AddTunnelStep(steps);

		Assert.That(RemoteMicroservices.Runs(steps), Is.False);
	}

	[Test]
	public void AddTunnelStep_Twice_AddsOne()
	{
		var config = TemplateConfig();

		RemoteMicroservices.AddTunnelStep(config.steps);

		Assert.That(config.steps.Count(s => s.name == RemoteMicroservices.TunnelStepName), Is.EqualTo(1));
		var tunnel = Step(config, RemoteMicroservices.TunnelStepName);
		Assert.That(tunnel.shell, Is.True);
		Assert.That(tunnel.waitForExit, Is.False);
		Assert.That(tunnel.readyWhenLogContains, Is.EqualTo(RemoteMicroservices.TunnelReadyMarker));
		Assert.That(LocalStackStacks.BuiltIn().TagsOf(tunnel), Is.Empty, "no stack picks it up by a tag");
	}

	[Test]
	public void Apply_LayersTheRegistryOntoTheDockerStepEverywhereItRuns()
	{
		var config = TemplateConfig();

		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		var docker = Step(config, RemoteMicroservices.DockerStepName);
		const string files = "compose -f docker-compose.yml -f docker-compose.remote-ms.yml ";
		Assert.That(docker.arguments, Is.EqualTo(files + "up -d --wait"));
		Assert.That(docker.stopArguments, Is.EqualTo(files + "stop"));
		Assert.That(docker.purgeStopArguments, Is.EqualTo(files + "down -v"));
		Assert.That(docker.environment["MS_REGISTRY_HOST"], Is.EqualTo("justin-registry.ms.example.com"));
		Assert.That(docker.environment["MS_CLICKHOUSE_HOST"], Is.EqualTo("justin-clickhouse.ms.example.com"));
		Assert.That(docker.environment, Does.ContainKey(LocalStackTemplate.LogRetentionVariable), "the template's own settings stay");
	}

	[Test]
	public void Apply_PointsTheGatewayAtTheDevelopersHostNames()
	{
		var config = TemplateConfig();

		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		var env = Step(config, RemoteMicroservices.GatewayStepName).environment;
		Assert.That(env["BEAMABLE_Beamo__WebsocketUri"], Is.EqualTo("wss://justin.ms.example.com/socket"));
		Assert.That(env["BEAMABLE_Beamo__DockerRegistryHostAndPort"], Is.EqualTo("justin-registry.ms.example.com:443"));
		Assert.That(env["BEAMABLE_Beamo__DockerRegistryProtocol"], Is.EqualTo("https"));
		// Deployed services' collectors are handed this endpoint, so their telemetry reaches the local ClickHouse.
		Assert.That(env["BEAMABLE_Beamo__Otel__ClickHouse__Endpoint__Host"], Is.EqualTo("justin-clickhouse.ms.example.com"));
		Assert.That(env["BEAMABLE_Beamo__Otel__ClickHouse__Endpoint__Port"], Is.EqualTo("443"));
		Assert.That(env["BEAMABLE_Beamo__Otel__ClickHouse__Endpoint__Protocol"], Is.EqualTo("https"));
		Assert.That(env["ASPNETCORE_ENVIRONMENT"], Is.EqualTo("Local"), "the template's own settings stay");
	}

	[Test]
	public void Apply_GivesTheBundleRuntimeTheGatewaysDeploySettings()
	{
		var config = TemplateConfig();

		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		var gateway = Step(config, RemoteMicroservices.GatewayStepName).environment;
		var runtime = Step(config, RemoteMicroservices.BundleRuntimeStepName).environment;
		foreach (var (key, value) in gateway.Where(e => e.Key.StartsWith("BEAMABLE_")))
		{
			Assert.That(runtime[key], Is.EqualTo(value), key);
		}

		Assert.That(runtime["BEAMABLE_Beamo__DockerRegistryHostAndPort"], Is.EqualTo("justin-registry.ms.example.com:443"));
		Assert.That(runtime["ASPNETCORE_URLS"], Is.EqualTo("http://localhost:5060"), "the template's own settings stay");
	}

	/// <summary>With the bundles module in the worker, the deploy settings go to the process whose entry runs it, and
	/// to no other worker process.</summary>
	[Test]
	public void Apply_GivesTheWorkerEntryThatRunsBundlesTheDeploySettings()
	{
		var apiDir = Path.Combine(Path.GetTempPath(), "beam-remote-ms-api-" + Guid.NewGuid().ToString("N"));
		try
		{
			var worker = Path.Combine(apiDir, "BeamableWorkerRuntime");
			Directory.CreateDirectory(worker);
			File.WriteAllText(Path.Combine(worker, "BeamableWorkerRuntime.csproj"), "<Project />");
			File.WriteAllText(Path.Combine(worker, "services.json"),
				"[{\"name\":\"worker\",\"modules\":[\"journey\"]},{\"name\":\"worker-bundles\",\"modules\":[\"bundles\"]}]");
			var config = TemplateConfig(apiDir);

			RemoteMicroservices.Apply(config.steps, Settings("justin"));

			Assert.That(config.steps.Any(s => s.name == RemoteMicroservices.BundleRuntimeStepName), Is.False);
			Assert.That(Step(config, "c# worker-bundles").environment["BEAMABLE_Beamo__DockerRegistryHostAndPort"],
				Is.EqualTo("justin-registry.ms.example.com:443"));
			Assert.That(Step(config, "c# worker").environment.ContainsKey("BEAMABLE_Beamo__DockerRegistryHostAndPort"), Is.False);
		}
		finally
		{
			Directory.Delete(apiDir, recursive: true);
		}
	}

	[Test]
	public void Apply_WithoutTheBundleRuntime_StillApplies()
	{
		var config = TemplateConfig();
		config.steps.RemoveAll(s => s.name == RemoteMicroservices.BundleRuntimeStepName);

		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		Assert.That(Step(config, RemoteMicroservices.GatewayStepName).environment["BEAMABLE_Beamo__DockerRegistryProtocol"], Is.EqualTo("https"));
	}

	[Test]
	public void Apply_GivesTheTunnelStepItsScript()
	{
		var config = TemplateConfig();

		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		var tunnel = Step(config, RemoteMicroservices.TunnelStepName);
		Assert.That(tunnel.arguments, Is.EqualTo(OperatingSystem.IsWindows()
			? RemoteMicroservices.TunnelPowerShellScript(Settings("justin"))
			: RemoteMicroservices.TunnelScript(Settings("justin"))));
		Assert.That(tunnel.shellKind, Is.EqualTo(OperatingSystem.IsWindows() ? "powershell" : "sh"));
	}

	[Test]
	public void Apply_Twice_ChangesNothingMore()
	{
		var once = TemplateConfig();
		RemoteMicroservices.Apply(once.steps, Settings("justin"));
		var twice = TemplateConfig();
		RemoteMicroservices.Apply(twice.steps, Settings("justin"));
		RemoteMicroservices.Apply(twice.steps, Settings("justin"));

		Assert.That(twice.steps.Select(s => s.name), Is.EqualTo(once.steps.Select(s => s.name)));
		foreach (var name in new[] { RemoteMicroservices.DockerStepName, RemoteMicroservices.GatewayStepName, RemoteMicroservices.BundleRuntimeStepName, RemoteMicroservices.TunnelStepName })
		{
			Assert.That(Step(twice, name).arguments, Is.EqualTo(Step(once, name).arguments), name);
			Assert.That(Step(twice, name).stopArguments, Is.EqualTo(Step(once, name).stopArguments), name);
			Assert.That(Step(twice, name).environment, Is.EquivalentTo(Step(once, name).environment), name);
		}
	}

	[Test]
	public void Apply_WithoutTheBackendsSteps_NamesTheMissingOne()
	{
		var steps = new List<LocalStackStep> { new LocalStackStep { name = RemoteMicroservices.TunnelStepName } };

		var e = Assert.Throws<CliException>(() => RemoteMicroservices.Apply(steps, Settings("justin")));
		Assert.That(e.Message, Does.Contain(RemoteMicroservices.DockerStepName));
	}

	[Test]
	public void StackProblems_NeedTheBackendHere()
	{
		var config = TemplateConfig();
		var backend = LocalStackStacks.BuiltIn().Resolve("backend:remote-ms", config).steps;
		var portalOnly = config.steps.Where(s => s.name.StartsWith("portal")).ToList();

		Assert.That(RemoteMicroservices.StackProblems(backend, runsLocal: true), Is.Empty);
		Assert.That(RemoteMicroservices.StackProblems(backend, runsLocal: false).Single(), Does.Contain("remote one"));
		var missing = RemoteMicroservices.StackProblems(portalOnly, runsLocal: true).Single();
		Assert.That(missing, Does.Contain(RemoteMicroservices.DockerStepName).And.Contain(RemoteMicroservices.GatewayStepName));
	}

	[Test]
	public void WithOverride_RejectsSomethingThatIsNotACompose()
	{
		Assert.Throws<CliException>(() => RemoteMicroservices.WithOverride("run --rm registry"));
	}

	[Test]
	public void ReversalEnvironment_IsRecordedOnlyForStepsStopCanReverse()
	{
		var config = TemplateConfig();
		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		var docker = LocalStackRunCommand.ReversalEnvironment(Step(config, RemoteMicroservices.DockerStepName), config);
		var gateway = LocalStackRunCommand.ReversalEnvironment(Step(config, RemoteMicroservices.GatewayStepName), config);

		Assert.That(docker["MS_REGISTRY_HOST"], Is.EqualTo("justin-registry.ms.example.com"),
			"stop runs the override too, which won't parse without it");
		Assert.That(docker["MS_CLICKHOUSE_HOST"], Is.EqualTo("justin-clickhouse.ms.example.com"));
		Assert.That(docker[LocalStackTemplate.LogRetentionVariable], Does.Not.Contain("${"), "tokens are substituted");
		Assert.That(gateway, Is.Null, "the gateway has no reversal, so nothing is recorded");
	}

	[Test]
	public void TunnelScript_ForwardsAllThreeSocketsAndSurvivesTokenSubstitution()
	{
		var script = RemoteMicroservices.TunnelScript(Settings("justin"));

		Assert.That(script, Does.Contain("dev='justin'"));
		Assert.That(script, Does.Contain("-R \"/run/tunnels/$dev.sock:127.0.0.1:8080\""));
		Assert.That(script, Does.Contain("-R \"/run/tunnels/$dev-registry.sock:127.0.0.1:5002\""));
		Assert.That(script, Does.Contain("-R \"/run/tunnels/$dev-clickhouse.sock:127.0.0.1:8123\""));
		Assert.That(script, Does.Contain("LocalCommand=echo " + RemoteMicroservices.TunnelReadyMarker));
		// The tunnel role may only start sessions with this document, which fixes the port at 22.
		Assert.That(script, Does.Contain("ssh_document='example-ssh'"));
		Assert.That(script, Does.Contain("--document-name $ssh_document\""));
		Assert.That(script, Does.Not.Contain("portNumber"));
		// Step arguments go through LocalStackConfigIO.Substitute, which rewrites ${...} tokens.
		Assert.That(script, Does.Not.Contain("${"));
	}

	[Test]
	public void TunnelPowerShellScript_ForwardsAllThreeSocketsAndSurvivesTokenSubstitution()
	{
		var script = RemoteMicroservices.TunnelPowerShellScript(Settings("justin"));

		Assert.That(script, Does.Contain("$dev = 'justin'"));
		Assert.That(script, Does.Contain("-R ('/run/tunnels/' + $dev + '.sock:127.0.0.1:8080')"));
		Assert.That(script, Does.Contain("-R ('/run/tunnels/' + $dev + '-registry.sock:127.0.0.1:5002')"));
		Assert.That(script, Does.Contain("-R ('/run/tunnels/' + $dev + '-clickhouse.sock:127.0.0.1:8123')"));
		Assert.That(script, Does.Contain("'LocalCommand echo " + RemoteMicroservices.TunnelReadyMarker + "'"));
		Assert.That(script, Does.Contain("$sshDocument = 'example-ssh'"));
		Assert.That(script, Does.Contain("--document-name ' + $sshDocument"));
		Assert.That(script, Does.Not.Contain("portNumber"));
		Assert.That(script, Does.Not.Contain("${"));
		// Windows PowerShell reads a BOM-less script as the ANSI code page.
		Assert.That(script.All(c => c < 128), Is.True, "ASCII only");
	}

	[Test]
	public void TunnelPowerShellScript_Parses()
	{
		if (!OperatingSystem.IsWindows())
		{
			Assert.Ignore("Windows PowerShell only.");
		}

		var path = Path.Combine(Path.GetTempPath(), $"beam-tunnel-test-{Guid.NewGuid():N}.ps1");
		try
		{
			File.WriteAllText(path, RemoteMicroservices.TunnelPowerShellScript(Settings("justin")));
			var check = "$errors = $null; [void][System.Management.Automation.Language.Parser]::ParseFile('" + path +
			            "', [ref]$null, [ref]$errors); $errors | ForEach-Object { $_.ToString() }";
			using var ps = Process.Start(new ProcessStartInfo("powershell", $"-NoProfile -Command \"{check}\"") { RedirectStandardOutput = true })!;
			var errors = ps.StandardOutput.ReadToEnd();
			ps.WaitForExit();

			Assert.That(errors.Trim(), Is.Empty);
		}
		finally
		{
			File.Delete(path);
		}
	}

	// The PowerShell loop's credentials: a profile, or keys in the environment, must reach every connection's assume-role.
	[TestCase(true)]
	[TestCase(false)]
	public void TunnelPowerShellScript_KeepsTheCallersCredentialsForEveryConnection(bool withProfile)
	{
		if (!OperatingSystem.IsWindows())
		{
			Assert.Ignore("Windows PowerShell only.");
		}

		var dir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			var bin = Path.Combine(dir, "bin");
			Directory.CreateDirectory(bin);
			var log = Path.Combine(dir, "assume.log");
			File.WriteAllText(Path.Combine(bin, "aws.cmd"),
				"@echo off\r\n" +
				"if \"%1 %2\"==\"sts assume-role\" (\r\n" +
				"  echo profile=%AWS_PROFILE% key=%AWS_ACCESS_KEY_ID%>>\"%ASSUME_LOG%\"\r\n" +
				"  echo AK SK TOKEN\r\n" +
				"  exit /b 0\r\n" +
				")\r\n" +
				"if \"%1 %2\"==\"ec2 describe-instances\" echo i-0123456789abcdef0\r\n" +
				"exit /b 0\r\n");
			File.WriteAllText(Path.Combine(bin, "ssh.cmd"), "@exit /b 255\r\n");
			File.WriteAllText(Path.Combine(bin, "ssh-keygen.cmd"), "@exit /b 0\r\n");
			var script = Path.Combine(dir, "tunnel.ps1");
			File.WriteAllText(script, RemoteMicroservices.TunnelPowerShellScript(Settings("justin")));

			var psi = new ProcessStartInfo("powershell", $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"")
			{
				RedirectStandardOutput = true, RedirectStandardError = true
			};
			psi.Environment["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
			psi.Environment["ASSUME_LOG"] = log;
			foreach (var name in new[] { "AWS_PROFILE", "AWS_DEFAULT_PROFILE", "AWS_ACCESS_KEY_ID", "AWS_SECRET_ACCESS_KEY", "AWS_SESSION_TOKEN" })
			{
				psi.Environment.Remove(name);
			}

			if (withProfile)
			{
				psi.Environment["AWS_PROFILE"] = "dev-profile";
			}
			else
			{
				psi.Environment["AWS_ACCESS_KEY_ID"] = "caller-key";
				psi.Environment["AWS_SECRET_ACCESS_KEY"] = "caller-secret";
			}

			using var ps = Process.Start(psi)!;
			var stdout = ps.StandardOutput.ReadToEndAsync();
			var stderr = ps.StandardError.ReadToEndAsync();
			// Each closed connection waits 5 seconds before the next.
			var deadline = DateTime.UtcNow.AddSeconds(30);
			while (DateTime.UtcNow < deadline && (!File.Exists(log) || File.ReadAllLines(log).Length < 2))
			{
				Thread.Sleep(100);
			}

			ps.Kill(entireProcessTree: true);
			ps.WaitForExit();

			var expected = withProfile ? "profile=dev-profile key=" : "profile= key=caller-key";
			var lines = File.Exists(log) ? File.ReadAllLines(log).Select(l => l.Trim()).ToArray() : Array.Empty<string>();
			Assert.That(lines.Length, Is.GreaterThanOrEqualTo(2), $"two connections in a row\n{stdout.Result}\n{stderr.Result}");
			Assert.That(lines, Is.All.EqualTo(expected), "no connection's role credentials leak into the next");
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void TunnelScript_IsValidSh()
	{
		if (System.OperatingSystem.IsWindows())
		{
			Assert.Ignore("POSIX sh only; Windows runs TunnelPowerShellScript.");
		}

		var path = Path.GetTempFileName();
		try
		{
			File.WriteAllText(path, RemoteMicroservices.TunnelScript(Settings("justin")));
			using var sh = Process.Start(new ProcessStartInfo("sh", $"-n \"{path}\"") { RedirectStandardError = true });
			var errors = sh!.StandardError.ReadToEnd();
			sh.WaitForExit();

			Assert.That(sh.ExitCode, Is.EqualTo(0), errors);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Test]
	public void Parse_TurnsBeamoIntoTheGatewaysVariables()
	{
		var env = Settings("justin").GatewayEnvironment;

		Assert.That(env["BEAMABLE_Beamo__Subnets__0"], Is.EqualTo("subnet-a"));
		Assert.That(env["BEAMABLE_Beamo__Subnets__1"], Is.EqualTo("subnet-b"));
		Assert.That(env["BEAMABLE_Beamo__ShouldAssignPublicIp"], Is.EqualTo("false"));
		Assert.That(env["BEAMABLE_Beamo__TaskRoleArn"], Is.EqualTo("arn:aws:iam::123456789012:role/example-task"));
		Assert.That(env["BEAMABLE_Beamo__DockerRegistrySecretArn"], Does.EndWith("example/registry-AbCdEf"));
	}

	[Test]
	public void Parse_ReadsTheTunnelAndDomain()
	{
		var settings = Settings("justin");

		Assert.That(settings.Region, Is.EqualTo("us-west-2"));
		Assert.That(settings.TunnelInstanceName, Is.EqualTo("example-tunnel"));
		Assert.That(settings.SshDocument, Is.EqualTo("example-ssh"));
		Assert.That(settings.TunnelUser, Is.EqualTo("tunnel"));
		Assert.That(settings.RoleArn, Is.EqualTo(RoleArn));
		Assert.That(settings.GatewayHost, Is.EqualTo("justin.ms.example.com"));
	}

	// The tunnel script puts these between single quotes and through token substitution.
	[TestCase("\"instanceName\": \"example-tunnel\"", "\"instanceName\": \"x'; rm -rf ~; '\"", "tunnel.instanceName")]
	[TestCase("\"sshDocument\": \"example-ssh\"", "\"sshDocument\": \"${HOME}\"", "tunnel.sshDocument")]
	[TestCase("\"region\": \"us-west-2\"", "\"region\": 5", "region")]
	[TestCase("\"user\": \"tunnel\"", "\"user\": \"\"", "tunnel.user")]
	[TestCase("\"domain\": \"ms.example.com\"", "\"domain\": \"ms example\"", "domain")]
	[TestCase("\"beamo\": {", "\"notBeamo\": {", "beamo")]
	public void Parse_RejectsSettingsTheScriptCantCarry(string from, string to, string named)
	{
		var (settings, problem) = RemoteMsSettings.Parse(ParameterJson.Replace(from, to), RoleArn, "justin");

		Assert.That(settings, Is.Null);
		Assert.That(problem, Does.Contain(named));
	}

	[Test]
	public void Parse_RejectsWhatIsntJson()
	{
		Assert.That(RemoteMsSettings.Parse("ParameterNotFound", RoleArn, "justin").problem, Does.Contain("JSON"));
	}

	[Test]
	public void Apply_GivesTheGatewayTheSharedSettings_ButItsOwnHostNamesWin()
	{
		var config = TemplateConfig();

		RemoteMicroservices.Apply(config.steps, Settings("justin"));

		var env = Step(config, RemoteMicroservices.GatewayStepName).environment;
		Assert.That(env["BEAMABLE_Beamo__Subnets__1"], Is.EqualTo("subnet-b"));
		Assert.That(env["BEAMABLE_Beamo__DockerRegistrySecretArn"], Does.EndWith("example/registry-AbCdEf"));
		Assert.That(env["BEAMABLE_Beamo__WebsocketUri"], Is.EqualTo("wss://justin.ms.example.com/socket"));
	}

	[Test]
	public void Locate_ReadsTheFileInTheBackendsCheckout()
	{
		var apiDir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			var config = TemplateConfig(apiDir);
			File.WriteAllText(Path.Combine(apiDir, RemoteMicroservices.SettingsFile),
				$"{{ \"roleArn\": \"{RoleArn}\", \"settingsParameter\": \"{ParameterArn}\" }}");

			var (found, problem) = RemoteMicroservices.Locate(config, config.steps);

			Assert.That(problem, Is.Null);
			Assert.That(found, Is.EqualTo((RoleArn, ParameterArn)));
		}
		finally
		{
			Directory.Delete(apiDir, true);
		}
	}

	[Test]
	public void Locate_SettingsVariablesWinOverTheFile()
	{
		var apiDir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			var config = TemplateConfig(apiDir);
			File.WriteAllText(Path.Combine(apiDir, RemoteMicroservices.SettingsFile),
				$"{{ \"roleArn\": \"{RoleArn}\", \"settingsParameter\": \"{ParameterArn}\" }}");
			config.variables ??= new Dictionary<string, string>();
			config.variables[RemoteMicroservices.RoleArnVariable] = "arn:aws:iam::210987654321:role/other";

			var (found, _) = RemoteMicroservices.Locate(config, config.steps);

			Assert.That(found, Is.EqualTo(("arn:aws:iam::210987654321:role/other", ParameterArn)));
		}
		finally
		{
			Directory.Delete(apiDir, true);
		}
	}

	[Test]
	public void Locate_WithoutTheFile_SaysWhereItLooked()
	{
		var apiDir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			var config = TemplateConfig(apiDir);

			var (_, problem) = RemoteMicroservices.Locate(config, config.steps);

			Assert.That(problem, Does.Contain(Path.Combine(apiDir, RemoteMicroservices.SettingsFile)).And.Contain("missing"));
		}
		finally
		{
			Directory.Delete(apiDir, true);
		}
	}

	[TestCase("arn:aws:iam::123456789012:role/x' ; true", "arn:aws:ssm:us-west-2:123456789012:parameter/p", "IAM role")]
	[TestCase("arn:aws:iam::123456789012:role/x", "/p", "SSM parameter")]
	public void Locate_RejectsWhatIsntAnArn(string roleArn, string parameterArn, string named)
	{
		var config = TemplateConfig();
		config.variables ??= new Dictionary<string, string>();
		config.variables[RemoteMicroservices.RoleArnVariable] = roleArn;
		config.variables[RemoteMicroservices.SettingsParameterVariable] = parameterArn;

		Assert.That(RemoteMicroservices.Locate(config, config.steps).problem, Does.Contain(named));
	}

	[Test]
	public void GetParameterArgs_TakeTheRegionAndNameFromTheArn()
	{
		Assert.That(RemoteMicroservices.GetParameterArgs(ParameterArn),
			Is.EqualTo("ssm get-parameter --region us-west-2 --name /example/settings --query Parameter.Value --output text"));
	}

	[Test]
	public void HostsEntry_SendsTheNamesHereAndIsMarked()
	{
		var settings = Settings("justin");

		Assert.That(RemoteMicroservices.HostsEntry(new[] { settings.RegistryHost, settings.ClickHouseHost }),
			Is.EqualTo("127.0.0.1 justin-registry.ms.example.com justin-clickhouse.ms.example.com " + RemoteMicroservices.HostsMarker));
	}

	[Test]
	public void Unresolved_IsOnlyTheNamesThatDontResolveHere()
	{
		var settings = Settings("justin");

		Assert.That(RemoteMicroservices.Unresolved(settings, host => host == settings.RegistryHost),
			Is.EqualTo(new[] { settings.ClickHouseHost }));
		Assert.That(RemoteMicroservices.Unresolved(settings, _ => true), Is.Empty);
		Assert.That(RemoteMicroservices.Unresolved(settings, _ => false),
			Is.EqualTo(new[] { settings.RegistryHost, settings.ClickHouseHost }), "the gateway name is never looked up here");
	}

	[Test]
	public void PreflightSessionName_FitsStsForTheLongestName()
	{
		var longest = new string('a', RemoteMicroservices.MaxNameLength);

		Assert.That(RemoteMicroservices.ValidateName(longest), Is.Null);
		Assert.That(RemoteMicroservices.PreflightSessionName(longest).Length, Is.LessThanOrEqualTo(64), "STS's RoleSessionName limit");
		Assert.That(("beam-tunnel-" + longest).Length, Is.LessThanOrEqualTo(64), "the tunnel script's session name");
	}

	[Test]
	public void RanIn_HoldsWhileAnyStepItChangesRuns()
	{
		var state = new LocalStackRunState
		{
			remoteMsHost = "justin.ms.example.com",
			steps = new List<LocalStackRunEntry> { new LocalStackRunEntry { name = RemoteMicroservices.DockerStepName } }
		};

		// Only the tunnel was stopped: the docker deps still run the remote way.
		Assert.That(RemoteMicroservices.RanIn(state, new[] { RemoteMicroservices.DockerStepName }), Is.True);
		Assert.That(RemoteMicroservices.RanIn(state, new[] { RemoteMicroservices.GatewayStepName }), Is.True);
		Assert.That(RemoteMicroservices.RanIn(state, new[] { "portal frontend" }), Is.False, "nothing it changed is left");
		Assert.That(RemoteMicroservices.RanIn(new LocalStackRunState(), new[] { RemoteMicroservices.DockerStepName }), Is.False,
			"started without it");
		Assert.That(RemoteMicroservices.RanIn(null, new[] { RemoteMicroservices.DockerStepName }), Is.False);
	}

	[Test]
	public void RanIn_ReadsRunStatesWrittenBeforeTheHost()
	{
		var state = new LocalStackRunState
		{
			steps = new List<LocalStackRunEntry> { new LocalStackRunEntry { name = RemoteMicroservices.TunnelStepName } }
		};

		Assert.That(RemoteMicroservices.RanIn(state, new[] { RemoteMicroservices.TunnelStepName }), Is.True);
	}

	[Test]
	public async Task AcceptsCertificate_AStalledServerIsNotACancellation()
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var port = ((IPEndPoint)listener.LocalEndpoint).Port;
		// Accepts the connection and never answers.
		var accepted = listener.AcceptTcpClientAsync();
		try
		{
			var url = $"http://127.0.0.1:{port}/v2/";

			Assert.That(await RemoteMicroservices.AcceptsCertificate(url, CancellationToken.None, TimeSpan.FromMilliseconds(300)), Is.True,
				"nothing to trust, and the stack carries on");

			using var cancelled = new CancellationTokenSource();
			cancelled.Cancel();
			Assert.ThrowsAsync<TaskCanceledException>(() =>
				RemoteMicroservices.AcceptsCertificate(url, cancelled.Token, TimeSpan.FromSeconds(30)), "the caller's own cancellation still propagates");
		}
		finally
		{
			listener.Stop();
			(await Task.WhenAny(accepted, Task.Delay(100)) as Task<TcpClient>)?.Result.Dispose();
		}
	}

	[Test]
	public void Watchdog_PollsAndRestartsWithTheStepsEnvironment()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Ignore("Uses a POSIX sh stub in place of docker.");
		}

		var config = TemplateConfig();
		RemoteMicroservices.Apply(config.steps, Settings("justin"));
		var target = LocalStackDockerWatchdog.DiscoverTargets(config.steps, config)
			.Single(t => t.step.name == RemoteMicroservices.DockerStepName);
		Assert.That(target.environment[LocalStackTemplate.LogRetentionVariable], Does.Not.Contain("${"), "substituted");

		// Like docker with the remote-ms override: it can't parse the compose files without MS_REGISTRY_HOST.
		var docker = Path.GetTempFileName();
		try
		{
			File.WriteAllText(docker, "#!/bin/sh\n" +
			                          "[ \"$MS_REGISTRY_HOST\" = justin-registry.ms.example.com ] || { echo 'required variable MS_REGISTRY_HOST is missing' >&2; exit 1; }\n" +
			                          "echo '{\"Service\":\"caddy\",\"Name\":\"api-caddy-1\",\"State\":\"running\"}'\n");
			File.SetUnixFileMode(docker, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

			Assert.That(LocalStackDockerWatchdog.Poll(target, docker).Select(c => c.service), Is.EqualTo(new[] { "caddy" }),
				"an empty poll would mean the watchdog sees nothing");
			Assert.That(LocalStackDockerWatchdog.Restart(target, docker, config, out var error), Is.True, error);
		}
		finally
		{
			File.Delete(docker);
		}
	}

	// The tunnel loop's credentials: a profile, or keys in the environment, must reach every connection's assume-role.
	[TestCase(true)]
	[TestCase(false)]
	public void TunnelScript_KeepsTheCallersCredentialsForEveryConnection(bool withProfile)
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Ignore("POSIX sh only; Windows runs TunnelPowerShellScript.");
		}

		var dir = Directory.CreateTempSubdirectory().FullName;
		try
		{
			var bin = Path.Combine(dir, "bin");
			Directory.CreateDirectory(bin);
			var log = Path.Combine(dir, "assume.log");
			void Stub(string name, string body)
			{
				var file = Path.Combine(bin, name);
				File.WriteAllText(file, "#!/bin/sh\n" + body + "\n");
				File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
			}

			Stub("aws", "case \"$1 $2\" in\n" +
			            "  'sts assume-role') echo \"profile=${AWS_PROFILE:-} key=${AWS_ACCESS_KEY_ID:-}\" >> \"$ASSUME_LOG\"; echo AK SK TOKEN;;\n" +
			            "  'ec2 describe-instances') echo i-0123456789abcdef0;;\n" +
			            "esac");
			Stub("ssh", "exit 255");
			Stub("sleep", "exit 0");
			var script = Path.Combine(dir, "tunnel.sh");
			File.WriteAllText(script, RemoteMicroservices.TunnelScript(Settings("justin")));

			var psi = new ProcessStartInfo("sh", script) { RedirectStandardOutput = true, RedirectStandardError = true };
			psi.Environment["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
			psi.Environment["ASSUME_LOG"] = log;
			foreach (var name in new[] { "AWS_PROFILE", "AWS_DEFAULT_PROFILE", "AWS_ACCESS_KEY_ID", "AWS_SECRET_ACCESS_KEY", "AWS_SESSION_TOKEN" })
			{
				psi.Environment.Remove(name);
			}

			if (withProfile)
			{
				psi.Environment["AWS_PROFILE"] = "dev-profile";
			}
			else
			{
				psi.Environment["AWS_ACCESS_KEY_ID"] = "caller-key";
				psi.Environment["AWS_SECRET_ACCESS_KEY"] = "caller-secret";
			}

			using var sh = Process.Start(psi)!;
			sh.StandardOutput.ReadToEndAsync();
			sh.StandardError.ReadToEndAsync();
			var deadline = DateTime.UtcNow.AddSeconds(10);
			while (DateTime.UtcNow < deadline && (!File.Exists(log) || File.ReadAllLines(log).Length < 3))
			{
				Thread.Sleep(50);
			}

			sh.Kill(entireProcessTree: true);
			sh.WaitForExit();

			var expected = withProfile ? "profile=dev-profile key=" : "profile= key=caller-key";
			var lines = File.Exists(log) ? File.ReadAllLines(log) : Array.Empty<string>();
			Assert.That(lines.Length, Is.GreaterThanOrEqualTo(3), "three connections in a row");
			Assert.That(lines, Is.All.EqualTo(expected), "no connection's role credentials leak into the next");
		}
		finally
		{
			Directory.Delete(dir, true);
		}
	}

	[TestCase("Error when retrieving token from sso: Token has expired and refresh failed", true)]
	[TestCase("The SSO session associated with this profile has expired or is otherwise invalid.", true)]
	[TestCase("An error occurred (ExpiredToken) when calling the GetCallerIdentity operation", false)]
	[TestCase("Unable to locate credentials.", false)]
	[TestCase(null, false)]
	public void LooksLikeExpiredSso(string output, bool expected)
	{
		Assert.That(RemoteMicroservices.LooksLikeExpiredSso(output), Is.EqualTo(expected));
	}

	[Test]
	public void ServiceNames_ReadsAListServicesAnswer()
	{
		var output = "arn:aws:ecs:us-west-2:123456789012:service/local-42/42-DE-7-Inventory\t" +
		             "arn:aws:ecs:us-west-2:123456789012:service/local-42/42-ZONE-8-ZoneSvc\n";
		Assert.That(RemoteMicroservices.ServiceNames(output), Is.EqualTo(new[] { "42-DE-7-Inventory", "42-ZONE-8-ZoneSvc" }));
	}

	[TestCase("None\n")]
	[TestCase("")]
	[TestCase(null)]
	public void ServiceNames_IsEmptyWithNothingDeployed(string output)
	{
		Assert.That(RemoteMicroservices.ServiceNames(output), Is.Empty);
	}

	[Test]
	public void DeleteServiceArgs_DeregistersTheScalingTargetThenForceDeletes()
	{
		var calls = RemoteMicroservices.DeleteServiceArgs("us-west-2", RemoteMicroservices.ClusterName("42"), "42-DE-7-Inventory");
		Assert.That(calls, Is.EqualTo(new[]
		{
			"application-autoscaling deregister-scalable-target --region us-west-2 --service-namespace ecs " +
			"--scalable-dimension ecs:service:DesiredCount --resource-id service/local-42/42-DE-7-Inventory",
			"ecs delete-service --region us-west-2 --cluster local-42 --service 42-DE-7-Inventory --force --output text --query service.serviceName",
		}));
	}

	[Test]
	public void ClusterName_MatchesTheOrchestrators()
	{
		// BeamableAPI's BeamoService.GetClusterName: "{environment}-{cid}", and local stacks run as "local".
		Assert.That(RemoteMicroservices.ClusterName("42"), Is.EqualTo("local-42"));
	}

	/// <summary>A fake <c>aws</c>: answers by the sub-command, and records every call.</summary>
	private sealed class FakeAws
	{
		public readonly List<string> Calls = new List<string>();
		public string Services = "arn:aws:ecs:us-west-2:123456789012:service/local-42/a\tarn:aws:ecs:us-west-2:123456789012:service/local-42/b";
		public Func<string, AwsPreflightService.CliOutcome> Deregister = _ => new AwsPreflightService.CliOutcome(true, "");
		public Func<string, AwsPreflightService.CliOutcome> Delete = _ => new AwsPreflightService.CliOutcome(true, "");
		public AwsPreflightService.CliOutcome Assume = new AwsPreflightService.CliOutcome(true, "{\"Credentials\":{}}");
		public AwsPreflightService.CliOutcome? List;

		public AwsPreflightService.CliOutcome Run(string aws, string arguments, string credentials)
		{
			lock (Calls)
			{
				Calls.Add(arguments);
			}

			if (arguments.StartsWith("sts assume-role"))
			{
				return Assume;
			}

			if (arguments.StartsWith("ecs list-services"))
			{
				return List ?? new AwsPreflightService.CliOutcome(true, Services);
			}

			var service = arguments.Contains("--resource-id")
				? arguments.Split("--resource-id service/local-42/")[1].Split(' ')[0]
				: arguments.Split("--service ")[1].Split(' ')[0];
			return arguments.StartsWith("application-autoscaling") ? Deregister(service) : Delete(service);
		}

		/// <summary>The calls so far, read under the lock <see cref="Run"/> records them under.</summary>
		public List<string> CallsSnapshot()
		{
			lock (Calls)
			{
				return Calls.ToList();
			}
		}

		public TimeSpan Budget = TimeSpan.FromSeconds(10);

		public List<string> DeleteServices(string roleArn = RoleArn, string region = "us-west-2", string cid = "42") =>
			RemoteMicroservices.DeleteServices(roleArn, region, cid, "aws", Run, Budget).OrderBy(n => n).ToList();
	}

	[Test]
	public void DeleteServices_DeletesEveryServiceInTheStacksCluster()
	{
		var aws = new FakeAws();
		Assert.That(aws.DeleteServices(), Is.EqualTo(new[] { "a", "b" }));
		Assert.That(aws.Calls[0], Does.StartWith($"sts assume-role --role-arn {RoleArn} --role-session-name beam-stop-42"));
		Assert.That(aws.Calls[1], Does.StartWith("ecs list-services --region us-west-2 --cluster local-42 "));
		Assert.That(aws.Calls, Has.All.Contain("--cli-read-timeout"), "every call is bounded");
		foreach (var service in new[] { "a", "b" })
		{
			var deregister = aws.Calls.FindIndex(c => c.Contains($"--resource-id service/local-42/{service} "));
			var delete = aws.Calls.FindIndex(c => c.Contains($"--service {service} "));
			Assert.That(deregister, Is.GreaterThan(1).And.LessThan(delete), "the scaling target goes first");
		}
	}

	[Test]
	public void DeleteServices_LeavesAServiceWhoseScalingTargetCantBeRemoved()
	{
		var aws = new FakeAws { Deregister = s => new AwsPreflightService.CliOutcome(s != "a", "AccessDeniedException") };
		Assert.That(aws.DeleteServices(), Is.EqualTo(new[] { "b" }));
		Assert.That(aws.Calls, Has.None.Contains("--service a "));
	}

	[Test]
	public void DeleteServices_DeletesAServiceWithNoScalingTarget()
	{
		var aws = new FakeAws { Deregister = _ => new AwsPreflightService.CliOutcome(false, "An error occurred (ObjectNotFoundException)") };
		Assert.That(aws.DeleteServices(), Is.EqualTo(new[] { "a", "b" }));
	}

	[Test]
	public void DeleteServices_CountsAServiceAlreadyBeingDeleted()
	{
		var aws = new FakeAws
		{
			Delete = s => s == "a" ? new AwsPreflightService.CliOutcome(false, "An error occurred (ServiceNotActiveException)") : new AwsPreflightService.CliOutcome(false, "ThrottlingException")
		};
		Assert.That(aws.DeleteServices(), Is.EqualTo(new[] { "a" }));
	}

	[TestCase("ServiceNotActiveException")]
	[TestCase("ServiceNotFoundException")]
	public void DeleteServices_CountsAServiceAlreadyGone(string error)
	{
		var aws = new FakeAws { Delete = _ => new AwsPreflightService.CliOutcome(false, $"An error occurred ({error}) when calling the DeleteService operation") };
		Assert.That(aws.DeleteServices(), Is.EqualTo(new[] { "a", "b" }));
	}

	[Test]
	public void DeleteServices_GivesUpAtItsBudget()
	{
		// A dead network: the first call alone would outlast the budget.
		var aws = new FakeAws { Budget = TimeSpan.FromMilliseconds(200) };
		var slow = new FakeAws();
		var watch = Stopwatch.StartNew();
		var deleted = RemoteMicroservices.DeleteServices(RoleArn, "us-west-2", "42", "aws",
			(a, arguments, c) => { Thread.Sleep(10000); return slow.Run(a, arguments, c); }, aws.Budget);
		Assert.That(deleted, Is.Empty);
		// Far from both the budget and the call's length, so a busy machine doesn't decide the result.
		Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
	}

	[Test]
	public void DeleteServices_StartsNoCallAfterItsBudget()
	{
		// Past the deadline a later deploy may have recreated the services, so the worker must not go on to delete them.
		var aws = new FakeAws();
		// The first call returns only when the test lets it, which is after the budget ran out.
		var firstCallMayReturn = new ManualResetEventSlim();
		RemoteMicroservices.DeleteServices(RoleArn, "us-west-2", "42", "aws",
			(a, arguments, c) =>
			{
				if (arguments.StartsWith("sts assume-role"))
				{
					firstCallMayReturn.Wait(TimeSpan.FromSeconds(30));
				}

				return aws.Run(a, arguments, c);
			}, TimeSpan.FromMilliseconds(100), out var worker);
		firstCallMayReturn.Set();

		// No sleep decides this: the worker is over, so every call it was going to make has been made.
		Assert.That(worker.Wait(TimeSpan.FromSeconds(30)), Is.True, "the worker ends once the call it was in returns");
		var calls = aws.CallsSnapshot();
		Assert.That(calls, Has.Count.EqualTo(1), string.Join("\n", calls));
	}

	[Test]
	public async Task Ask_StopsWaitingWhenTheRunThatWouldAnswerIsGone()
	{
		var path = Path.Combine(Path.GetTempPath(), $"control-{Guid.NewGuid():N}", "local-stack.run.json");
		var watch = Stopwatch.StartNew();
		var answer = await LocalStackControl.Ask(path, new LocalStackControlRequest { action = "stop", items = new List<string>() },
			TimeSpan.FromMinutes(1), CancellationToken.None, () => false);
		Assert.That(answer, Is.Null);
		Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
	}

	[Test]
	public void DeleteServices_StopsAtAMissingCluster()
	{
		var aws = new FakeAws { List = new AwsPreflightService.CliOutcome(false, "An error occurred (ClusterNotFoundException)") };
		Assert.That(aws.DeleteServices(), Is.Empty);
		Assert.That(aws.Calls, Has.Count.EqualTo(2));
	}

	[Test]
	public void DeleteServices_StopsWhenTheRoleCantBeAssumed()
	{
		var aws = new FakeAws { Assume = new AwsPreflightService.CliOutcome(false, "ExpiredToken") };
		Assert.That(aws.DeleteServices(), Is.Empty);
		Assert.That(aws.Calls, Has.Count.EqualTo(1));
	}

	[TestCase(null, "us-west-2", "42", Description = "not a :remote-ms stack")]
	[TestCase(RoleArn, "us-west-2", null, Description = "no saved login")]
	[TestCase(RoleArn, "us-west-2", "42 --cluster local-7", Description = "a cid that isn't one")]
	[TestCase(RoleArn, "us-west-2", "local-7", Description = "a cluster name instead of a cid")]
	[TestCase(RoleArn, "--endpoint-url=http://example.com", "42", Description = "a region that isn't one")]
	[TestCase("arn:aws:iam::1:role/x --profile y", "us-west-2", "42", Description = "a role that isn't one")]
	public void DeleteServices_CallsNothingWithoutAValidRoleRegionAndCid(string roleArn, string region, string cid)
	{
		var aws = new FakeAws();
		Assert.That(aws.DeleteServices(roleArn, region, cid), Is.Empty);
		Assert.That(aws.Calls, Is.Empty);
	}

	[Test]
	public void RunState_KeepsWhatStopNeedsToDeleteServices()
	{
		var path = Path.Combine(Path.GetTempPath(), $"run-state-{Guid.NewGuid():N}.json");
		try
		{
			LocalStackRunStateIO.Save(path, new LocalStackRunState { remoteMsRoleArn = RoleArn, remoteMsRegion = "us-west-2", remoteMsTarget = "local" });
			var loaded = LocalStackRunStateIO.Load(path);
			Assert.That((loaded.remoteMsRoleArn, loaded.remoteMsRegion, loaded.remoteMsTarget), Is.EqualTo((RoleArn, "us-west-2", "local")));

			// Written before these fields: stop deletes nothing.
			File.WriteAllText(path, "{\"remoteMsHost\":\"jane.example.com\",\"steps\":[]}");
			Assert.That(LocalStackRunStateIO.Load(path).remoteMsRoleArn, Is.Null);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[Test]
	public void HoldExit_HoldsUntilDisposed()
	{
		var lifecycle = new cli.Services.AppLifecycle();
		var server = new cli.Services.AppLifecycle();
		var first = lifecycle.HoldExit();
		var second = lifecycle.HoldExit();
		Assert.That(server.ExitHeld, Is.True, "another invocation in the same process (beam server serve) waits too");
		first.Dispose();
		first.Dispose();
		Assert.That(lifecycle.ExitHeld, Is.True, "disposing one hold twice doesn't release another");
		second.Dispose();
		Assert.That(lifecycle.ExitHeld, Is.False);
	}

	[Test]
	public void StillRuns_EndsWhenTheRunsBoardGoesOrIsReplaced()
	{
		var path = Path.Combine(Path.GetTempPath(), $"board-{Guid.NewGuid():N}", LocalStackBoardIO.FileName);
		var board = new LocalStackBoardSnapshot { stack = "s", attached = true, runnerPid = Environment.ProcessId, startedUtc = DateTime.UtcNow };
		try
		{
			LocalStackBoardIO.Save(path, board);
			var seen = LocalStackBoardIO.Load(path);
			Assert.That(LocalStackBoardIO.StillRuns(path, seen), Is.True);

			LocalStackBoardIO.Save(path, new LocalStackBoardSnapshot
			{
				stack = "s", attached = true, runnerPid = Environment.ProcessId, startedUtc = board.startedUtc.AddSeconds(1)
			});
			Assert.That(LocalStackBoardIO.StillRuns(path, seen), Is.False, "another run in the same process (beam server serve)");

			LocalStackBoardIO.Clear(path);
			Assert.That(LocalStackBoardIO.StillRuns(path, seen), Is.False, "the run ended, though its process lives on");
		}
		finally
		{
			Directory.Delete(Path.GetDirectoryName(path), true);
		}
	}
}
