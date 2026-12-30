using Beamable.Common.Dependencies;
using cli.DeploymentCommands;
using cli.Deployment.Services;
using cli.Services;
using cli.Services.Web;
using cli.Commands.Project;
using Beamable.Server;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Locator;
using Microsoft.Extensions.Logging;
using Microsoft.OpenApi.Exceptions;
using Moq;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace cli.Tests;

public class DeploymentBuildTests
{
    private string _root = null!;
    private BeamoLocalManifest _manifest = null!;

    [OneTimeSetUp]
    public void RegisterBuildTools()
    {
        if (MSBuildLocator.CanRegister) MSBuildLocator.RegisterDefaults();
    }

    [SetUp]
    public void Setup()
    {
        _root = Directory.CreateTempSubdirectory("beam deployment ").FullName;
        _manifest = new BeamoLocalManifest { ServiceDefinitions = new(), HttpMicroserviceLocalProtocols = new() };
    }

    [TearDown]
    public void Cleanup()
    {
        foreach (var protocol in _manifest.HttpMicroserviceLocalProtocols.Values)
            protocol.Metadata.msbuildProject.ProjectCollection.UnloadAllProjects();
        Directory.Delete(_root, true);
    }

    private BeamoServiceDefinition Service(string name, bool optOut = false)
    {
        var path = Path.Combine(_root, name + ".csproj");
        File.WriteAllText(path, $"""
            <Project>
              <PropertyGroup>
                <TargetFramework>net9.0</TargetFramework>
                <BeamPreventPortalExtensionClients>{optOut}</BeamPreventPortalExtensionClients>
              </PropertyGroup>
              <Target Name="GeneratePortalExtensionClients" Condition="'$(BeamPreventPortalExtensionClients)' != 'true'" />
            </Project>
            """);
        var project = new Project(path, null, null, new ProjectCollection());
        var service = new BeamoServiceDefinition
        {
            BeamoId = name, ProjectPath = path, AbsoluteProjectPath = path,
            Protocol = BeamoProtocolType.HttpMicroservice, OpenApiPath = Path.Combine(_root, name + ".json")
        };
        _manifest.ServiceDefinitions.Add(service);
        _manifest.HttpMicroserviceLocalProtocols.Add(name,
            new HttpMicroserviceLocalProtocol { Metadata = new CsharpProjectMetadata { msbuildProject = project } });
        return service;
    }

    private string Extension(string name, params string[] services)
    {
        var path = Path.Combine(_root, name);
        _manifest.ServiceDefinitions.Add(new BeamoServiceDefinition
        {
            BeamoId = name, ProjectPath = Path.Combine(path, "package.json"),
            Protocol = BeamoProtocolType.PortalExtension,
            PortalExtensionDefinition = new PortalExtensionDef
            {
                AbsolutePath = path, Name = name,
                Properties = new PortalExtensionPackageProperties { MicroserviceDependencies = services.ToList() }
            }
        });
        return Path.Combine(path, "beamable", "clients");
    }

    private static void WriteSpec(string path, string name)
    {
        var json = """
            {
              "openapi":"3.0.1",
              "info":{"title":"NAME","version":"1"},
              "x-beamable-federated-components-v2":[{"federationId":"player-inventory","interface":"Test.IExample","federationClassName":"Impl"}],
              "paths":{"/Get":{"post":{"x-beamable-operation-method-type":"ClientCallableAttribute",
                "responses":{"200":{"description":"OK","content":{"application/json":{"schema":{"$ref":"#/components/schemas/NAMEResult"}}}}}}}},
              "components":{"schemas":{"NAMEResult":{"type":"object","properties":{"value":{"type":"string"}}}}}
            }
            """;
        File.WriteAllText(path, json.Replace("NAME", name));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task CleanPortalDependencyRestoresNuGetTargetOnceAndBatchesFederatedClients(bool customOutput)
    {
        // Use a local package so the target really is absent until NuGet generates obj imports.
        using (var package = ZipFile.Open(Path.Combine(_root, "PortalFixture.1.0.0.nupkg"), ZipArchiveMode.Create))
        {
            using (var manifest = new StreamWriter(package.CreateEntry("PortalFixture.nuspec").Open()))
                manifest.Write("""
                    <package><metadata><id>PortalFixture</id><version>1.0.0</version>
                      <authors>Tests</authors><description>Portal import fixture</description>
                    </metadata></package>
                    """);
            // Set OutDir before the SDK derives TargetDir and the executable path.
            if (customOutput)
            {
                using var props = new StreamWriter(package.CreateEntry("build/PortalFixture.props").Open());
                props.Write("""
                    <Project>
                      <PropertyGroup><OutDir>$(MSBuildProjectDirectory)/custom output/</OutDir></PropertyGroup>
                    </Project>
                    """);
            }
            using var targets = new StreamWriter(package.CreateEntry("build/PortalFixture.targets").Open());
            targets.Write("""
                <Project>
                  <Target Name="GeneratePortalExtensionClients" AfterTargets="AfterBuild"
                          Condition="'$(BeamPreventPortalExtensionClients)' != 'true'">
                    <Error Text="A nested portal command would have run." />
                  </Target>
                  <Target Name="generate-oapi" AfterTargets="AfterBuild">
                    <Copy SourceFiles="current.json" DestinationFiles="$(TargetDir)beam_openApi.json" />
                  </Target>
                </Project>
                """);
        }

        var service = Service("A");
        var path = service.AbsoluteProjectPath;
        // The fallback runs the service. Its imported build hook writes the spec to TargetDir.
        File.WriteAllText(Path.Combine(_root, "Program.cs"), "return 0;");
        File.WriteAllText(path, """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <RestoreSources>$(MSBuildProjectDirectory)</RestoreSources>
                <RestorePackagesPath>$(MSBuildProjectDirectory)/packages</RestorePackagesPath>
                <NuGetAudit>false</NuGetAudit>
              </PropertyGroup>
              <ItemGroup><PackageReference Include="PortalFixture" Version="1.0.0" /></ItemGroup>
            </Project>
            """);
        var protocol = _manifest.HttpMicroserviceLocalProtocols["A"];
        protocol.Metadata.msbuildProject.ProjectCollection.UnloadAllProjects();
        protocol.Metadata = ProjectContextUtil.FindCsharpProjects(_root, new[] { path }, shareProjectImports: true).Single();
        service.OpenApiPath = Path.Combine(_root, "bin", "Debug", "net10.0", "beam_openApi.json");
        WriteSpec(Path.Combine(_root, "current.json"), "A");
        var first = Extension("First", "A");
        var second = Extension("Second", "A");
        var selected = new List<BeamoServiceDefinition> { service };
        Assert.That(new DeploymentBuild(_manifest, selected).DeferPortalClients, Is.False);

        var lines = new List<string>();
        using var timing = PublishTiming.Begin("plan", () => 0, lines.Add);
        await DeploymentBuild.RestorePortalImports(_manifest, selected, "dotnet", path, CancellationToken.None);
        var build = new DeploymentBuild(_manifest, selected);
        Assert.That(build.DeferPortalClients, Is.True);
        if (customOutput)
        {
            var spec = Path.Combine(_root, "custom output", "beam_openApi.json");
            Assert.That(service.OpenApiPath, Is.EqualTo(spec));
            Assert.That(protocol.ExpectedOpenApiDocPath, Is.EqualTo(spec));
        }
        await build.PrepareHost(customOutput ? "must-not-run" : "dotnet", 2, CancellationToken.None);
        var config = await build.LoadFederations(service, "net10.0", customOutput ? "dotnet" : "must-not-run", CancellationToken.None);
        Assert.That(File.Exists(service.OpenApiPath), Is.True, service.OpenApiPath);
        Assert.That(config.Federations["player-inventory"].Single().Interface, Is.EqualTo("IExample"));
        await build.GenerateClients();
        foreach (var clients in new[] { first, second })
            Assert.That(File.ReadAllText(Path.Combine(clients, "AClient.ts")), Does.Contain("player-inventory"));
        await DeploymentBuild.RestorePortalImports(_manifest, selected, "must-not-run", path, CancellationToken.None);
        timing.Finish();
        Assert.That(lines.Single(l => l.Contains("phase=portal.restore subject=")), Does.Contain("outcome=ok"));
    }

    [Test]
    public async Task PortalRestoreRefreshesSharedReferencesButLeavesUnselectedProjectsAlone()
    {
        string ProjectFile(string name, string references = "")
        {
            var dir = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
            var path = Path.Combine(dir, name + ".csproj");
            File.WriteAllText(path, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <UseSharedCompilation>false</UseSharedCompilation>
                    <RestoreSources>$(MSBuildProjectDirectory)</RestoreSources>
                    <NuGetAudit>false</NuGetAudit>
                  </PropertyGroup>
                  <ItemGroup>{references}</ItemGroup>
                  <Import Project="../AfterRestore.targets" Condition="Exists('obj/{name}.csproj.nuget.g.targets')" />
                </Project>
                """);
            return path;
        }

        File.WriteAllText(Path.Combine(_root, "AfterRestore.targets"), """
            <Project>
              <PropertyGroup><BeamClientGenOutputDir>../A/bin/beamApp/support/</BeamClientGenOutputDir></PropertyGroup>
              <Target Name="GeneratePortalExtensionClients" Condition="'$(BeamPreventPortalExtensionClients)' != 'true'" />
            </Project>
            """);
        var solution = Path.Combine(_root, "All services.slnx");
        File.WriteAllText(solution, """
            <Solution>
              <Project Path="A/A.csproj" />
              <Project Path="Shared/Shared.csproj" />
              <Project Path="Other/Other.csproj" />
            </Solution>
            """);
        var service = Service("A");
        var paths = new[] { ProjectFile("A", """<ProjectReference Include="../Shared/Shared.csproj" />"""),
            ProjectFile("Shared"), ProjectFile("Other") };
        service.AbsoluteProjectPath = paths[0];
        var projects = ProjectContextUtil.FindCsharpProjects(_root, paths, shareProjectImports: true);
        var protocol = _manifest.HttpMicroserviceLocalProtocols["A"];
        protocol.Metadata.msbuildProject.ProjectCollection.UnloadAllProjects();
        protocol.Metadata = projects[0];
        Extension("Portal", "A");
        var selected = new List<BeamoServiceDefinition> { service };
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var start = Environment.TickCount64;
        using var timing = PublishTiming.Begin("plan", () => Environment.TickCount64 - start, TestContext.Progress.WriteLine);
        await DeploymentBuild.RestorePortalImports(_manifest, selected, "dotnet", solution, deadline.Token);
        timing.Finish();
        Assert.That(new DeploymentBuild(_manifest, selected).DeferPortalClients, Is.True);
        Assert.That(projects[1].msbuildProject.GetPropertyValue("BeamClientGenOutputDir"), Is.Not.Empty);
        Assert.That(File.Exists(Path.Combine(_root, "Other", "obj", "Other.csproj.nuget.g.targets")), Is.True);
        Assert.That(projects[2].msbuildProject.GetPropertyValue("BeamClientGenOutputDir"), Is.Empty);
    }

    [Test]
    public async Task CancellingPortalRestoreStopsTheRunningProcess()
    {
        var service = Service("A");
        Extension("Portal", "A");
        var project = _manifest.HttpMicroserviceLocalProtocols["A"].Metadata.msbuildProject;
        project.Xml.RemoveChild(project.Xml.Targets.Single());
        project.SetProperty("MSBuildProjectExtensionsPath", _root);
        project.ReevaluateIfNecessary();

        // Block inside a real restore target so cancelling before process startup cannot pass.
        var slow = Path.Combine(_root, "Slow.proj");
        var wait = OperatingSystem.IsWindows() ? "ping -n 31 127.0.0.1 &gt;nul" : "sleep 30";
        File.WriteAllText(slow, $"""
            <Project>
              <Target Name="Restore">
                <WriteLinesToFile File="started" Lines="ready" />
                <Exec Command="{wait}" />
              </Target>
            </Project>
            """);
        var lines = new List<string>();
        using var timing = PublishTiming.Begin("plan", () => 0, lines.Add);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var restore = DeploymentBuild.RestorePortalImports(_manifest, new() { service }, "dotnet", slow, deadline.Token);
        while (!restore.IsCompleted && !File.Exists(Path.Combine(_root, "started")))
            await Task.Delay(20, deadline.Token);
        Assert.That(restore.IsCompleted, Is.False, string.Join(Environment.NewLine, lines));
        var pid = int.Parse(lines.Single(l => l.Contains("pid=")).Split("pid=")[1].Split(' ')[0]);
        using var process = System.Diagnostics.Process.GetProcessById(pid);
        deadline.Cancel();
        Assert.CatchAsync<OperationCanceledException>(async () => await restore.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.That(process.HasExited, Is.True);
        Assert.That(lines, Has.Some.Contains("outcome=cancelled"));
    }

    [Test]
    public async Task FailedPortalRestoreLeavesGenerationWithMSBuild()
    {
        var service = Service("A");
        Extension("First", "A");
        var selected = new List<BeamoServiceDefinition> { service };
        var project = _manifest.HttpMicroserviceLocalProtocols["A"].Metadata.msbuildProject;
        project.Xml.RemoveChild(project.Xml.Targets.Single());
        project.SetProperty("MSBuildProjectExtensionsPath", _root);
        project.ReevaluateIfNecessary();
        var lines = new List<string>();
        using var timing = PublishTiming.Begin("plan", () => 0, lines.Add);
        await DeploymentBuild.RestorePortalImports(_manifest, selected, "dotnet",
            Path.Combine(_root, "missing.sln"), CancellationToken.None);
        timing.Finish();
        Assert.That(lines.Single(l => l.Contains("phase=portal.restore subject=")), Does.Contain("outcome=failed"));
        Assert.That(new DeploymentBuild(_manifest, selected).DeferPortalClients, Is.False);
    }

    [Test]
    public async Task MissingPortalTargetSkipsRestoreForOptOutFilteredAndAlreadyRestoredProjects()
    {
        var service = Service("A");
        var selected = new List<BeamoServiceDefinition> { service };
        var project = _manifest.HttpMicroserviceLocalProtocols["A"].Metadata.msbuildProject;
        project.Xml.RemoveChild(project.Xml.Targets.Single());
        project.SetProperty("MSBuildProjectExtensionsPath", _root);
        project.ReevaluateIfNecessary();
        Task Check() => DeploymentBuild.RestorePortalImports(_manifest, selected, "must-not-run",
            service.AbsoluteProjectPath, CancellationToken.None);
        await Check(); // No extensions.
        Extension("First", "A");
        project.SetProperty(DeploymentBuild.PortalProperty, "True");
        await Check();
        project.SetProperty(DeploymentBuild.PortalProperty, "false");
        File.WriteAllText(Path.Combine(_root, "A.csproj.nuget.g.targets"), "<Project />");
        await Check();
        Assert.That(new DeploymentBuild(_manifest, selected).DeferPortalClients, Is.False);
        File.Delete(Path.Combine(_root, "A.csproj.nuget.g.targets"));
        Extension("Second", "A", "Unselected");
        await Check();
        Assert.That(new DeploymentBuild(_manifest, selected).DeferPortalClients, Is.False);
    }

    [Test]
    public async Task HostBuildSharesReferencesAndGeneratesUpstreamSpecBeforeDependentCompiles()
    {
        DeploymentBuild.HostProject ProjectFile(string name, string references)
        {
            var dir = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
            var path = Path.Combine(dir, name + ".csproj");
            WriteSpec(Path.Combine(dir, "current.json"), name);
            File.WriteAllText(path, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <TargetFramework>net10.0</TargetFramework>
                    <UseSharedCompilation>false</UseSharedCompilation>
                    <RestoreSources>$(MSBuildProjectDirectory)</RestoreSources>
                    <NuGetAudit>false</NuGetAudit>
                  </PropertyGroup>
                  <ItemGroup>{references}</ItemGroup>
                  <Target Name="GeneratePortalExtensionClients" AfterTargets="AfterBuild"
                          Condition="'$(BeamPreventPortalExtensionClients)' != 'true'">
                    <Error Text="A nested portal command would have run." />
                  </Target>
                  <Target Name="generate-oapi" AfterTargets="AfterBuild">
                    <WriteLinesToFile File="builds.txt" Lines="built" />
                    <Copy SourceFiles="current.json" DestinationFiles="$(TargetDir)beam_openApi.json" />
                  </Target>
                  <Target Name="CheckUpstream" BeforeTargets="CoreCompile" Condition="'$(MSBuildProjectName)'=='B'">
                    <Error Condition="!Exists('../A/bin/$(Configuration)/net10.0/beam_openApi.json')" Text="Missing upstream spec." />
                  </Target>
                </Project>
                """);
            return new(name, path, "net10.0");
        }

        var sharedProject = ProjectFile("Shared", "");
        const string shared = """<ProjectReference Include="../Shared/Shared.csproj" />""";
        var a = ProjectFile("A", shared);
        var b = ProjectFile("B", shared + """<ProjectReference Include="../A/A.csproj" GenerateBeamClient="true" />""");
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        var lines = new List<string>();
        using var root = PublishTiming.Begin("plan", () => 0, line =>
        {
            lines.Add(line);
            TestContext.Progress.WriteLine(line);
        });
        BeamoServiceDefinition Local(DeploymentBuild.HostProject host)
        {
            var definition = Service(host.Id);
            definition.AbsoluteProjectPath = host.Project;
            definition.OpenApiPath = host.Spec("Debug");
            var metadata = _manifest.HttpMicroserviceLocalProtocols[host.Id].Metadata.msbuildProject;
            metadata.SetProperty("TargetFramework", host.Framework);
            if (host == b)
            {
                metadata.ProjectCollection.LoadProject(sharedProject.Project);
                metadata.ProjectCollection.LoadProject(a.Project);
                metadata.AddItem("ProjectReference", a.Project).Single().SetMetadataValue("GenerateBeamClient", "true");
            }
            return definition;
        }
        var service = Local(a);
        var selected = new List<BeamoServiceDefinition> { Local(b), service };
        var clients = Extension("Extension", "A", "B");
        var build = new DeploymentBuild(_manifest, selected);
        await build.PrepareReleaseReferences("dotnet", 2, deadline.Token);
        Assert.That(File.Exists(a.Spec("Release")), Is.True);
        Assert.That(File.Exists(b.Spec("Release")), Is.False);
        Assert.That(build.Specifications, Is.Empty);

        await build.PrepareHost("dotnet", 2, deadline.Token);
        root.Finish();
        Assert.That(build.Specifications.Values, Is.EquivalentTo(new[] { a.Spec("Debug"), b.Spec("Debug") }));
        Assert.That(File.ReadAllLines(Path.Combine(_root, "Shared", "builds.txt")), Has.Length.EqualTo(2));
        Assert.That(lines, Has.Some.Contains("phase=msbuild.generate-oapi count=5"));
        var config = await build.LoadFederations(service, "net10.0", "must-not-run", CancellationToken.None);
        Assert.That(config.Federations["player-inventory"].Single().Interface, Is.EqualTo("IExample"));
        await build.GenerateClients();
        var client = Path.Combine(clients, "AClient.ts");
        Assert.That(File.ReadAllText(client), Does.Contain("player-inventory"));
        var index = Path.Combine(clients, "types", "index.ts");
        Assert.That(File.ReadAllText(index), Does.Contain("AResult").And.Contain("BResult"));

        // An incremental build that removes a federation must refresh both consumers.
        File.WriteAllText(Path.Combine(_root, "A", "current.json"),
            """{"openapi":"3.0.1","info":{"title":"A","version":"2"},"paths":{}}""");
        var next = new DeploymentBuild(_manifest, selected);
        await next.PrepareHost("dotnet", 2, deadline.Token);
        config = await next.LoadFederations(service, "net10.0", "must-not-run", CancellationToken.None);
        Assert.That(config.Federations, Is.Empty);
        await next.GenerateClients();
        Assert.That(File.ReadAllText(client), Does.Not.Contain("player-inventory").And.Not.Contain("federationIds"));
        Assert.That(File.ReadAllText(index), Does.Contain("BResult").And.Not.Contain("AResult"));
    }

    [Test]
    public void DeploymentScanSkipsWhitespaceOnlyProject()
    {
        var path = Path.Combine(_root, "Empty.csproj");
        File.WriteAllText(path, "  \n ");
        Assert.That(ProjectContextUtil.FindCsharpProjects(_root, new[] { path }, shareProjectImports: true), Is.Empty);
    }

    [Test]
    public void DeployScanReusesImportsOnlyWithinOneInvocation()
    {
        var props = Path.Combine(_root, "shared.props");
        File.WriteAllText(props, "<Project><PropertyGroup><BeamServiceScope>zone</BeamServiceScope></PropertyGroup></Project>");
        var paths = new[] { "Inventory", "Player" }.Select(name =>
        {
            var path = Path.Combine(_root, name + ".csproj");
            File.WriteAllText(path, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                    <Import Project="shared.props" />
                    <PropertyGroup><TargetFramework>net9.0</TargetFramework><BeamId>{name}</BeamId></PropertyGroup>
                </Project>
                """);
            return path;
        }).ToArray();
        var first = ProjectContextUtil.FindCsharpProjects(_root, paths, shareProjectImports: true);
        Assert.That(first.Select(p => p.properties.BeamId), Is.EqualTo(new[] { "Inventory", "Player" }));
        Assert.That(first[0].msbuildProject.ProjectCollection, Is.SameAs(first[1].msbuildProject.ProjectCollection));
        Assert.That(first[1].properties.ServiceScope, Is.EqualTo("zone"));
        File.WriteAllText(props, "<Project />");
        var second = ProjectContextUtil.FindCsharpProjects(_root, paths, shareProjectImports: true);
        Assert.That(second[1].properties.ServiceScope, Is.Empty);
        Assert.That(second[0].msbuildProject.ProjectCollection, Is.Not.SameAs(first[0].msbuildProject.ProjectCollection));
    }

    [Test]
    public async Task DiscoveryReusesParsedSpecButReloadObservesRemoval()
    {
        var path = Service("Inventory").OpenApiPath;
        Assert.That(BeamoServiceDefinition.ExtractFederations(null).Federations, Is.Empty);
        WriteSpec(path, "Inventory");
        var (_, document) = await BeamoServiceDefinition.TryGetOpenApiDocument(path);
        File.WriteAllText(path, """{"openapi":"3.0.1","info":{"title":"Inventory","version":"2"},"paths":{}}""");

        var discovered = BeamoServiceDefinition.ExtractFederations(document);
        Assert.That(discovered.Federations["player-inventory"].Single().Interface, Is.EqualTo("IExample"));
        Assert.That((await BeamoServiceDefinition.ReloadFederationsData(path)).Federations, Is.Empty);
    }

    [Test]
    public async Task FailedFallbackWarnsWithoutTreatingAnOldSpecAsFresh()
    {
        // The metadata-only project has no Run target. The dotnet invocation must fail.
        var service = Service("Fallback");
        var build = new DeploymentBuild(_manifest, new() { service });
        var dir = Directory.CreateDirectory(Path.Combine(_root, "bin", "Release", "net9.0", "unix-x64"));
        var spec = Path.Combine(dir.FullName, "beam_openApi.json");
        WriteSpec(spec, "Fallback");
        var previous = File.GetLastWriteTimeUtc(spec);
        var logger = new Mock<ILogger>();
        logger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        var saved = BeamableZLoggerProvider.LogContext.Value;
        try
        {
            BeamableZLoggerProvider.LogContext.Value = logger.Object;
            var config = await build.LoadFederations(service, "net9.0", "dotnet", CancellationToken.None);
            Assert.That(config.Federations, Has.Count.EqualTo(1));
            Assert.That(DeploymentBuild.IsFresh(spec, previous), Is.False);
            Assert.That(build.Specifications, Is.Empty);
            var path = service.OpenApiPath;
            File.Move(spec, path);
            // Projects with a non-standard OutDir used this document before coordinated builds.
            config = await build.LoadFederations(service, "net9.0", "dotnet", CancellationToken.None);
            Assert.That(config.Federations, Has.Count.EqualTo(1));
            Assert.That(build.Specifications, Is.Empty);
            File.Delete(path);
            Assert.That((await BeamoServiceDefinition.ReloadFederationsData(path, "Fallback")).Federations, Is.Empty);
            File.WriteAllText(path, """{"openapi":"3.0.1","paths":{}}""");
            Assert.ThrowsAsync<OpenApiException>(() => BeamoServiceDefinition.ReloadFederationsData(path, "Fallback"));
            var warnings = logger.Invocations.Where(i => i.Method.Name == "Log" && (LogLevel)i.Arguments[0] == LogLevel.Warning)
                .Select(i => i.Arguments[2].ToString()).ToList();
            Assert.That(warnings, Has.Some.Contains("Fallback").And.Contains("stale"));
            Assert.That(warnings, Has.Some.Contains("missing for Fallback"));
            Assert.That(warnings, Has.Some.Contains("federation components of Fallback"));
        }
        finally { BeamableZLoggerProvider.LogContext.Value = saved; }
    }

    [Test]
    public async Task SequentialZonePlanUsesFreshFallbackForBothComponentsAndPortalClients()
    {
        _manifest.EmbeddedMongoDbLocalProtocols = new();
        var service = Service("Zone");
        service.ServiceScope = "zone";
        service.ShouldBeEnabledOnRemote = false; // Exercise the real plan path without a Docker daemon.
        Service("Realm").ShouldBeEnabledOnRemote = true;
        var clients = Extension("ZoneExtension", "Zone");
        _manifest.ServiceDefinitions.Last().ServiceScope = "zone";
        _manifest.HttpMicroserviceLocalProtocols["Zone"].Metadata.msbuildProject.SetProperty("TargetFramework", "net10.0");
        WriteSpec(service.OpenApiPath, "Stale");
        File.WriteAllText(service.OpenApiPath, File.ReadAllText(service.OpenApiPath).Replace("player-inventory", "old"));
        WriteSpec(Path.Combine(_root, "current.json"), "Zone");
        File.WriteAllText(service.AbsoluteProjectPath, """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <RestoreSources>$(MSBuildProjectDirectory)</RestoreSources>
                <NuGetAudit>false</NuGetAudit>
              </PropertyGroup>
              <ItemGroup><None Update="current.json" CopyToOutputDirectory="Always" /></ItemGroup>
              <Target Name="GeneratePortalExtensionClients" AfterTargets="AfterBuild"
                      Condition="'$(BeamPreventPortalExtensionClients)' != 'true'">
                <Error Text="A nested portal command would have run." />
              </Target>
            </Project>
            """);
        File.WriteAllText(Path.Combine(_root, "Program.cs"), """
            using System;
            using System.IO;
            if (Array.IndexOf(args, "--generate-oapi") < 0) return 1;
            var output = Environment.GetEnvironmentVariable("OPEN_API_OUTPUT_PATH");
            Directory.CreateDirectory(output);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "current.json"), Path.Combine(output, "beam_openApi.json"), true);
            return 0;
            """);

        var dependencies = new Mock<IDependencyProvider>(MockBehavior.Strict);
        dependencies.Setup(x => x.GetService<IAppContext>()).Returns(Mock.Of<IAppContext>(x => x.DotnetPath == "dotnet"));
        dependencies.Setup(x => x.GetService<AppLifecycle>()).Returns(new AppLifecycle());
        var (manifest, _) = await DeployUtil.CreateReleaseManifestFromLocal(new PlanDeploymentCommandArgs(),
            dependencies.Object, _manifest, null, 2, useSequentialBuild: true, scope: DeployScope.Zone);
        Assert.That(File.Exists(Path.Combine(_root, "bin", "Release", "net10.0", "unix-x64", "beam_openApi.json")), Is.True);
        var reference = manifest.manifest.Single();
        Assert.That(reference.serviceName, Is.EqualTo("Zone"));
        Assert.That(reference.components.Value.Single().name, Is.EqualTo("IExample/player-inventory"));
        var client = File.ReadAllText(Path.Combine(clients, "ZoneClient.ts"));
        Assert.That(client, Does.Contain("BeamZoneSdk").And.Contain("player-inventory"));
        Assert.That(File.ReadAllText(Path.Combine(clients, "types", "index.ts")),
            Does.Contain("ZoneResult").And.Not.Contain("Stale"));
    }

    [Test]
    public void CollectorPreparationRequiresMatchingVersionPathsAndTool()
    {
        Service("A");
        var p = _manifest.HttpMicroserviceLocalProtocols["A"].Metadata.msbuildProject;
        var runtime = Path.Combine(_root, "Beamable.Microservice.Runtime.targets");
        File.WriteAllText(runtime, """
            <Project>
              <PropertyGroup><BeamCollectorExists>false</BeamCollectorExists></PropertyGroup>
              <Target Name="ResolveAndCopyCollectorFiles" />
            </Project>
            """);
        p.Xml.AddImport(runtime);
        p.SetProperty("BeamProjectType", "service");
        p.SetProperty("BeamCollectorVersion", CollectorManager.Version);
        p.SetProperty("BeamableDotnetPath", "dotnet");
        p.SetProperty("BeamableTool", "beam");
        p.SetProperty("BeamCollectorBinaryFilepath", Path.Combine(_root, "host"));
        p.SetProperty("BeamCollectorConfigFilepath", Path.Combine(_root, CollectorManager.configFileName));
        p.ReevaluateIfNecessary();
        bool Eligible() => DeploymentCollector.UsesDefaultCollector(p, _root, "host");
        Assert.That(Eligible(), Is.True);
        Assert.That(DeploymentCollector.UsesDefaultCollector(p, _root, "custom"), Is.False);
        foreach (var (key, value) in new[] { ("BeamDisableCollectorResolution", "True"),
                     ("BeamCollectorVersion", "other"), ("BeamableTool", "custom"), ("BeamCollectorConfigFilepath", "custom") })
        {
            var original = p.GetPropertyValue(key);
            p.SetProperty(key, value);
            Assert.That(Eligible(), Is.False);
            p.SetProperty(key, original);
        }

        p.Xml.AddTarget("ResolveAndCopyCollectorFiles");
        p.ReevaluateIfNecessary();
        Assert.That(Eligible(), Is.False, "A custom collector target must remain MSBuild-owned.");
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task CollectorPreparationReusesWarmFilesAndRepairsPartialPair(bool partial)
    {
        var config = Path.Combine(_root, CollectorManager.configFileName);
        if (partial) File.WriteAllText(config, "original");
        int calls = 0;
        Task<CollectorInfo> Resolve(string folder, bool download, OSPlatform os, Architecture arch)
        {
            calls++;
            Assert.That(download, Is.True);
            var binary = Path.Combine(folder, CollectorManager.GetCollectorName(os, arch));
            File.WriteAllText(binary, "binary");
            var yaml = Path.Combine(folder, CollectorManager.configFileName);
            if (!File.Exists(yaml)) File.WriteAllText(yaml, "fresh");
            return Task.FromResult(new CollectorInfo { filePath = binary, configFilePath = yaml });
        }
        for (int i = 0; i < 2; i++)
            await DeploymentCollector.PrepareFiles(_root, OSPlatform.Linux, Architecture.X64, Resolve, CancellationToken.None);
        Assert.That(calls, Is.EqualTo(1));
        Assert.That(File.ReadAllText(config), Is.EqualTo(partial ? "original" : "fresh"));
        Assert.That(File.ReadAllText(Path.Combine(_root, "collector-linux-amd64")), Is.EqualTo("binary"));
        Assert.That(Directory.GetDirectories(_root), Is.Empty);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task FailedCollectorResolutionLeavesNoPartialBinary(bool fail)
    {
        Task<CollectorInfo> Resolve(string folder, bool download, OSPlatform os, Architecture arch)
        {
            File.WriteAllText(Path.Combine(folder, "collector-linux-amd64"), "partial");
            if (fail) throw new IOException("interrupted");
            return Task.FromResult(new CollectorInfo());
        }

        await DeploymentCollector.PrepareFiles(_root, OSPlatform.Linux, Architecture.X64, Resolve, CancellationToken.None);
        Assert.That(Directory.GetFileSystemEntries(_root), Is.Empty);
    }

    [Test]
    public async Task ConcurrentCollectorPreparationNeverReplacesAnotherPlansFiles()
    {
        var config = Path.Combine(_root, CollectorManager.configFileName);
        var binary = Path.Combine(_root, "collector-linux-amd64");
        Task<CollectorInfo> Resolve(string folder, bool download, OSPlatform os, Architecture arch)
        {
            foreach (var path in new[] { config, binary })
            {
                File.WriteAllText(Path.Combine(folder, Path.GetFileName(path)), "staged");
                File.WriteAllText(path, "already published");
            }
            return Task.FromResult(new CollectorInfo());
        }

        await DeploymentCollector.PrepareFiles(_root, OSPlatform.Linux, Architecture.X64, Resolve, CancellationToken.None);
        Assert.That(File.ReadAllText(config), Is.EqualTo("already published"));
        Assert.That(File.ReadAllText(binary), Is.EqualTo("already published"));
        Assert.That(Directory.GetDirectories(_root), Is.Empty);
    }

    [Test]
    public void OverlapRequiresCompleteStagingAndKnownDockerInputs()
    {
        var service = Service("A");
        var library = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "Shared")).FullName, "Shared.csproj");
        File.WriteAllText(library, """
            <Project Sdk="Microsoft.NET.Sdk">
                <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        File.WriteAllText(service.AbsoluteProjectPath, """
            <Project Sdk="Microsoft.NET.Sdk">
                <PropertyGroup><TargetFramework>net9.0</TargetFramework></PropertyGroup>
                <ItemGroup><ProjectReference Include="Shared/Shared.csproj" /></ItemGroup>
            </Project>
            """);
        var projects = ProjectContextUtil.FindCsharpProjects(_root, new[] { service.AbsoluteProjectPath, library }, shareProjectImports: true);
        _manifest.HttpMicroserviceLocalProtocols["A"].Metadata.msbuildProject.ProjectCollection.UnloadAllProjects();
        _manifest.HttpMicroserviceLocalProtocols["A"].Metadata = projects[0];
        service.ShouldBeEnabledOnRemote = true;
        service.OpenApiPath = Path.Combine(_root, "bin", "Debug", "net9.0", "beam_openApi.json");
        var selected = new List<BeamoServiceDefinition> { service };
        var build = new DeploymentBuild(_manifest, selected);
        var dockerfile = Path.Combine(_root, "Dockerfile");
        _manifest.HttpMicroserviceLocalProtocols["A"].AbsoluteDockerfilePath = dockerfile;
        var reports = new Dictionary<string, BuildImageSourceOutput>();
        var app = Path.Combine(_root, "bin", "beamApp", "app");
        var support = Path.Combine(_root, "bin", "beamApp", "support");
        var template = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory,
            "../../../../beamable.templates/templates/BeamService/Dockerfile"));
        File.Copy(template, dockerfile);
        bool Eligible(int workers = 4) => build.CanOverlapImages(_manifest, selected, reports, workers);
        Assert.That(Eligible(), Is.False);
        reports["A"] = new BuildImageSourceOutput
        {
            service = "A", outputDirApp = app, outputDirSupport = support,
            report = new ProjectErrorReport { isSuccess = true }
        };
        Assert.That(Eligible(), Is.False);
        Directory.CreateDirectory(app);
        Directory.CreateDirectory(support);
        Assert.That(Eligible(), Is.False);
        File.WriteAllText(Path.Combine(app, "A.dll"), "staged");
        Assert.That(Eligible(), Is.False, "Missing ignore rules");
        var ignore = Path.Combine(_root, ".dockerignore");
        File.Copy(Path.Combine(Path.GetDirectoryName(template)!, ".dockerignore"), ignore);
        Assert.That(Eligible(1), Is.False);
        Assert.That(Eligible(), Is.True, "Template with a shared library");
        File.WriteAllText(dockerfile + ".dockerignore", "");
        Assert.That(Eligible(), Is.False, "Dockerfile-specific override");
        File.Delete(dockerfile + ".dockerignore");
        var originalRules = File.ReadAllText(ignore);
        File.AppendAllText(ignore, "\n!**/obj/**\n");
        Assert.That(Eligible(), Is.False, "Restore outputs exposed to Docker");
        File.WriteAllText(ignore, originalRules);
        var shared = projects[1].msbuildProject;
        var originalOutput = shared.GetPropertyValue("OutDir");
        shared.SetProperty("OutDir", support);
        Assert.That(Eligible(), Is.False, "A shared project writes to Docker inputs");
        shared.SetProperty("OutDir", originalOutput);
        Assert.That(Eligible(), Is.True);
        shared.SetProperty("BeamClientGenOutputDir", support);
        Assert.That(Eligible(), Is.False, "Shared client generation writes to Docker inputs");
        shared.SetProperty("BeamClientGenOutputDir", Path.Combine("obj", "BeamGenerated"));
        var project = projects[0].msbuildProject;
        project.SetProperty("BeamOapiOutputDir", app);
        Assert.That(Eligible(), Is.False, "OpenAPI generation writes to Docker inputs");
        project.SetProperty("BeamOapiOutputDir", Path.Combine("bin", "Debug", "net9.0"));
        Assert.That(Eligible(), Is.True);
        var hook = shared.Xml.AddTarget("CustomOutput");
        hook.AfterTargets = "AfterBuild";
        hook.AddTask("WriteLinesToFile").SetParameter("File", Path.Combine(support, "marker"));
        shared.ReevaluateIfNecessary();
        Assert.That(Eligible(), Is.False, "An arbitrary shared build hook can overwrite staged files");
        shared.Xml.RemoveChild(hook);
        shared.ReevaluateIfNecessary();
        Assert.That(Eligible(), Is.True);
        File.AppendAllText(dockerfile, "\nCOPY . /custom/\n");
        Assert.That(Eligible(), Is.False);
    }

    [Test]
    public void ParallelImageProgressIsSerializedPerCommand()
    {
        var active = 0;
        var collisions = 0;
        var names = new HashSet<string>();
        var report = DeployUtil.SerializeProgress((name, ratio, known, service) =>
        {
            if (Interlocked.Increment(ref active) != 1) Interlocked.Increment(ref collisions);
            Thread.SpinWait(10000);
            names.Add(name);
            Interlocked.Decrement(ref active);
        });
        Parallel.For(0, 100, i => report($"build {i}", 0, serviceName: i.ToString()));
        Assert.That(collisions, Is.Zero);
        Assert.That(names, Has.Count.EqualTo(100));
    }

    [TestCase(1)]
    [TestCase(4)]
    public async Task UnverifiedImagesReadReleaseBeforeFallbackPublishOrDebugBuild(int workers)
    {
        var dll = Path.Combine(_root, "Shared.dll");
        var marker = Path.Combine(_root, "settings.txt");
        void Write(string configuration)
        {
            File.WriteAllText(dll, $"Shared {configuration}");
            File.WriteAllText(marker, configuration);
        }
        byte[] Hash() => System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(dll));
        Write("Release");
        var release = Hash();
        var hold = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var order = new List<int>();
        var work = DeploymentBuild.BuildStagedImages(4, workers, n =>
        {
            Assert.That(n, Is.EqualTo(workers));
            Write("Debug");
            return Task.CompletedTask;
        }, async i =>
        {
            order.Add(i);
            if (i == 0 || i == 2) Write("Fallback " + i);
            else
            {
                Assert.That(Hash(), Is.EqualTo(release));
                Assert.That(File.ReadAllText(marker), Is.EqualTo("Release"));
                if (i == 3) await hold.Task;
                Assert.That(Hash(), Is.EqualTo(release));
                Assert.That(File.ReadAllText(marker), Is.EqualTo("Release"));
            }
            return new BuildImageOutput { success = true, service = i.ToString() };
        }, CancellationToken.None, overlap: false, needsPublish: i => i == 0 || i == 2);
        Assert.That(order, Is.EqualTo(new[] { 1, 3 }));
        Assert.That(File.ReadAllText(marker), Is.EqualTo("Release"));
        hold.SetResult(true);
        Assert.That((await work).Select(r => r.service), Is.EqualTo(new[] { "0", "1", "2", "3" }));
        Assert.That(order, Is.EqualTo(new[] { 1, 3, 0, 2 }));
        Assert.That(File.ReadAllText(marker), Is.EqualTo("Debug"));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ImageFailureDrainsReadersAndSkipsHostAndFallback(bool cancel)
    {
        using var cts = new CancellationTokenSource();
        var held = new TaskCompletionSource<BuildImageOutput>(TaskCreationOptions.RunContinuationsAsynchronously);
        var work = DeploymentBuild.BuildStagedImages(5, 2, _ => throw new AssertionException("Unexpected host build"), i =>
        {
            if (i == 1) return held.Task;
            Assert.That(i, Is.EqualTo(2));
            if (cancel) cts.Cancel();
            return Task.FromResult(new BuildImageOutput { service = "failed", success = false });
        }, cts.Token, overlap: false, needsPublish: i => i == 0);
        Assert.That(work.IsCompleted, Is.False);
        held.SetResult(new BuildImageOutput { service = "finished", success = true });
        if (cancel) Assert.CatchAsync<OperationCanceledException>(async () => await work);
        else Assert.That((await work).Select(r => r.service), Is.EqualTo(new[] { "finished", "failed" }));
    }

    [Test]
    public async Task OverlapSharesBudgetAndJoinsBothStagesInSelectionOrder()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstImage = new TaskCompletionSource<BuildImageOutput>(TaskCreationOptions.RunContinuationsAsynchronously);
        int hostWorkers = 0;
        var images = new List<int>();
        var work = DeploymentBuild.BuildStagedImages(3, 5, n => { hostWorkers = n; return gate.Task; },
            i =>
            {
                images.Add(i);
                return i == 0 ? firstImage.Task : Task.FromResult(new BuildImageOutput { success = true, service = i.ToString() });
            }, CancellationToken.None, overlap: true);
        Assert.That(hostWorkers, Is.EqualTo(3));
        Assert.That(images, Is.EqualTo(new[] { 0, 1, 2 }));
        Assert.That(work.IsCompleted, Is.False);
        gate.SetResult(true);
        Assert.That(work.IsCompleted, Is.False);
        firstImage.SetResult(new BuildImageOutput { success = true, service = "0" });
        Assert.That((await work).Select(r => r.service), Is.EqualTo(new[] { "0", "1", "2" }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task OverlapStopsSchedulingOnCancellationOrFailedImageAndDrainsHost(bool cancel)
    {
        using var cts = new CancellationTokenSource();
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int started = 0;
        var work = DeploymentBuild.BuildStagedImages(10, 4, _ => gate.Task, i =>
        {
            started++;
            if (cancel) cts.Cancel();
            return Task.FromResult(new BuildImageOutput { service = "failed", success = false });
        }, cts.Token, overlap: true);
        Assert.That(work.IsCompleted, Is.False);
        gate.SetResult(true);
        if (cancel) Assert.CatchAsync<OperationCanceledException>(async () => await work);
        else Assert.That((await work).Single().service, Is.EqualTo("failed"));
        Assert.That(started, Is.EqualTo(1));
    }

    [Test]
    public async Task FallbackWritersWaitForEachOtherAndReleaseAfterFailure()
    {
        var build = new DeploymentBuild(_manifest, new());
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = build.Fallback(() => gate.Task, CancellationToken.None);
        var entered = false;
        var second = build.Fallback(() => Task.FromResult(entered = true), CancellationToken.None);
        Assert.That(entered, Is.False);
        gate.SetException(new IOException());
        Assert.ThrowsAsync<IOException>(() => first);
        Assert.That(await second.WaitAsync(TimeSpan.FromSeconds(5)), Is.True);
    }

    [Test]
    public async Task NoExtensionsAndExplicitOptOutDoNotGenerateClients()
    {
        var service = Service("A", optOut: true);
        var build = new DeploymentBuild(_manifest, new() { service });
        Assert.That(build.DeferPortalClients, Is.True);
        await build.GenerateClients();
        WriteSpec(service.OpenApiPath, "A");
        var path = Extension("Extension", "A");
        await new DeploymentBuild(_manifest, new() { service }).GenerateClients();
        Assert.That(Directory.Exists(path), Is.False);
    }

    [TestCase("", false)]
    [TestCase("'$(OtherProperty)' != 'true'", false)]
    [TestCase("'$(BeamPreventPortalExtensionClients)' != 'true' Or '1' == '1'", false)]
    [TestCase("'$(BeamPreventPortalExtensionClients)' != 'true'", true)]
    public async Task PortalOwnershipIncludesSharedTargets(string condition, bool supported)
    {
        var a = Service("A");
        var project = _manifest.HttpMicroserviceLocalProtocols["A"].Metadata.msbuildProject;
        var path = Path.Combine(_root, "Shared.csproj");
        File.WriteAllText(path, $"""
            <Project>
              <Target Name="GeneratePortalExtensionClients" Condition="{condition}" AfterTargets="AfterBuild" />
            </Project>
            """);
        project.ProjectCollection.LoadProject(path);
        project.AddItem("ProjectReference", path);
        var clients = Extension("Extension", "A");
        WriteSpec(a.OpenApiPath, "A");
        var build = new DeploymentBuild(_manifest, new() { a });
        Assert.That(build.DeferPortalClients, Is.EqualTo(supported));
        await build.GenerateClients();
        Assert.That(File.Exists(Path.Combine(clients, "AClient.ts")), Is.EqualTo(supported));
    }

    [Test]
    public void MixedRuntimePlanDoesNotBatchAlongsideAnUnconditionalTarget()
    {
        var services = new List<BeamoServiceDefinition> { Service("A"), Service("B") };
        Extension("Extension", "A", "B");
        var legacy = _manifest.HttpMicroserviceLocalProtocols["B"].Metadata.msbuildProject;
        legacy.Xml.Targets.Single().Condition = "";
        legacy.ReevaluateIfNecessary();
        Assert.That(new DeploymentBuild(_manifest, services).DeferPortalClients, Is.False);
    }

    [Test]
    public async Task FilteredPlanWithCrossScopeDependencyLeavesGenerationToMSBuild()
    {
        var service = Service("Zone");
        service.ServiceScope = "zone";
        service.OpenApiPath = Path.Combine(_root, "bin", "Debug", "net9.0", "beam_openApi.json");
        Service("Realm");
        var clients = Extension("Extension", "Zone", "Realm");
        _manifest.ServiceDefinitions.Last().ServiceScope = "zone";
        var build = new DeploymentBuild(_manifest, new() { service });
        Assert.That(build.DeferPortalClients, Is.False);
        await build.PrepareHost("must-not-run", 2, CancellationToken.None);
        await build.GenerateClients();
        Assert.That(Directory.Exists(clients), Is.False);
    }

    [Test]
    public async Task AGeneratorThatWaitedForItsTurnReadsTheCurrentDocuments()
    {
        var a = Service("A");
        WriteSpec(a.OpenApiPath, "A");
        var clients = Extension("Extension", "A");
        using var release = new ManualResetEventSlim();
        using var holding = new ManualResetEventSlim();
        var first = Task.Run(() => PortalClientSet.Publish(Path.Combine(_root, "Extension"), () =>
        {
            holding.Set();
            Assert.That(release.Wait(TimeSpan.FromSeconds(30)), Is.True);
            return (new List<WebClientCodeGenerator>(), new List<string>());
        }));
        Assert.That(holding.Wait(TimeSpan.FromSeconds(30)), Is.True);
        var second = Task.Run(() => GeneratePortalExtensionClientsCommand.Generate(_manifest.ServiceDefinitions, new[] { "A" }, null));
        await Task.Delay(500); // Long enough to read the document if it were read before the lock.
        File.WriteAllText(a.OpenApiPath, File.ReadAllText(a.OpenApiPath).Replace("AResult", "NewerResult"));
        release.Set();
        await Task.WhenAll(first, second);
        Assert.That(File.ReadAllText(Path.Combine(clients, "AClient.ts")), Does.Contain("Types.NewerResult"));
    }

    [Test]
    public async Task EachExtensionGetsOnePassWithAllClientsAndFederationData()
    {
        var a = Service("A");
        var b = Service("B");
        var other = Service("Other");
        var first = Extension("First", "A", "B");
        var second = Extension("Second", "A");
        var build = new DeploymentBuild(_manifest, new() { a, b, other });
        Assert.That(build.DeferPortalClients, Is.True);
        WriteSpec(a.OpenApiPath, "A");
        WriteSpec(b.OpenApiPath, "B");

        var messages = new List<string>();
        using var root = PublishTiming.Begin("plan", () => 0, line => { lock (messages) messages.Add(line); });
        await build.GenerateClients();
        root.Finish();
        Assert.That(messages, Has.Some.Contains("phase=portal.clients count=2"));
        Assert.That(File.ReadAllText(Path.Combine(first, "AClient.ts")), Does.Contain("player-inventory"));
        Assert.That(File.Exists(Path.Combine(first, "BClient.ts")), Is.True);
        Assert.That(File.Exists(Path.Combine(first, "OtherClient.ts")), Is.False);
        Assert.That(File.Exists(Path.Combine(second, "AClient.ts")), Is.True);
        var types = File.ReadAllText(Path.Combine(first, "types", "index.ts"));
        Assert.That(types, Does.Contain("AResult").And.Contain("BResult"));
    }

    [TestCase("Undiscovered")]
    [TestCase(null)]
    public async Task UndiscoveredDependencyOnCleanCheckoutWritesMatchingTypes(string dependency)
    {
        var a = Service("A");
        WriteSpec(a.OpenApiPath, "A");
        Extension("Malformed");
        _manifest.ServiceDefinitions.Last().PortalExtensionDefinition.Properties = null!;
        var clients = Extension("Partial", "A", dependency);
        var index = Path.Combine(clients, "types", "index.ts");
        await GeneratePortalExtensionClientsCommand.Generate(_manifest.ServiceDefinitions, new[] { "A" }, null);
        Assert.That(File.Exists(Path.Combine(clients, "AClient.ts")), Is.True);
        Assert.That(File.ReadAllText(index), Does.Contain("export type AResult"));
    }

    /// <summary>Type-checks a consumer that expects each client's <c>get</c> to return the given type.</summary>
    private static async Task TypeCheck(string clients, params (string Service, string Dto)[] expected)
    {
        // Use the compiler pinned by cli/local-web/pnpm-lock.yaml. No compiler is shipped with the CLI.
        var compiler = Environment.GetEnvironmentVariable("BEAM_TEST_TSC") ?? Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory, "../../../../local-web/node_modules/typescript/bin/tsc"));
        if (!File.Exists(compiler)) Assert.Ignore("Install cli/local-web dependencies or set BEAM_TEST_TSC to typescript/bin/tsc.");
        File.WriteAllText(Path.Combine(clients, "sdk.d.ts"), """
            declare module '@beamable/sdk' {
              export interface BeamBase {}
              export interface BeamZoneSdk {}
              export class BeamMicroServiceClient {
                constructor(beam: BeamBase | BeamZoneSdk);
                request<T>(args: unknown): Promise<T>;
              }
            }
            """);
        File.WriteAllText(Path.Combine(clients, "consumer.ts"), "import * as Types from './types';\n" + string.Concat(
            expected.Select(e => $"import {{ {e.Service}Client }} from './{e.Service}Client'; declare const {e.Service}: {e.Service}Client; " +
                                 $"export const {e.Service}Result: Promise<Types.{e.Dto}> = {e.Service}.get();\n")));
        var start = new System.Diagnostics.ProcessStartInfo("node")
        {
            WorkingDirectory = clients, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            ArgumentList = { compiler, "--noEmit", "--strict", "--target", "es2020", "--module", "commonjs", "sdk.d.ts", "consumer.ts" }
        };
        using var process = System.Diagnostics.Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        Assert.That(process.ExitCode, Is.Zero, await output + await errors);
    }

    [Test]
    public async Task PartialPortalClientsTypeCheckBeforeAndAfterRecovery()
    {
        var a = Service("A");
        WriteSpec(a.OpenApiPath, "A");
        var clients = Extension("Partial", "A", "B");
        var independent = Extension("Independent", "A");
        Task Generate() => GeneratePortalExtensionClientsCommand.Generate(_manifest.ServiceDefinitions, new[] { "A" }, null);

        await Generate();
        await TypeCheck(clients, ("A", "AResult"));
        // B has never had a client here, so A's client and types must keep following A's document.
        var original = File.ReadAllText(a.OpenApiPath);
        File.WriteAllText(a.OpenApiPath, original.Replace("AResult", "NewerResult"));
        await Generate();
        await TypeCheck(clients, ("A", "NewerResult"));
        File.WriteAllText(a.OpenApiPath, original);

        var b = Service("B");
        b.ServiceScope = "zone";
        WriteSpec(b.OpenApiPath, "B");
        await Generate();
        File.Delete(b.OpenApiPath);
        File.WriteAllText(a.OpenApiPath, original.Replace("AResult", "ChangedResult"));
        await Generate();
        await TypeCheck(clients, ("A", "AResult"), ("B", "BResult"));
        await TypeCheck(independent, ("A", "ChangedResult"));
        WriteSpec(b.OpenApiPath, "B");
        await Generate();
        await TypeCheck(clients, ("A", "ChangedResult"), ("B", "BResult"));
    }

    [Test]
    public async Task ReorderedFieldsOfASharedTypeStillGenerateBothClients()
    {
        var a = Service("A");
        var b = Service("B");
        var clients = Extension("Both", "A", "B");
        void Spec(BeamoServiceDefinition service, string properties)
        {
            WriteSpec(service.OpenApiPath, service.BeamoId);
            File.WriteAllText(service.OpenApiPath, File.ReadAllText(service.OpenApiPath)
                .Replace(service.BeamoId + "Result", service.BeamoId + ".SharedResult")
                .Replace("\"value\":{\"type\":\"string\"}", properties));
        }
        const string value = "\"value\":{\"type\":\"string\"}";
        const string count = "\"count\":{\"type\":\"integer\",\"format\":\"int32\"}";
        Spec(a, value + "," + count);
        Spec(b, count + "," + value);
        await GeneratePortalExtensionClientsCommand.Generate(_manifest.ServiceDefinitions, new[] { "A", "B" }, null);
        await TypeCheck(clients, ("A", "SharedResult"), ("B", "SharedResult"));
        Assert.That(File.ReadAllText(Path.Combine(clients, "types", "index.ts")).Split("export type SharedResult"), Has.Length.EqualTo(2));
    }

    [Test]
    public async Task InterleavedWebGenerationDoesNotChangePortalClientLanguage()
    {
        var a = Service("A");
        WriteSpec(a.OpenApiPath, "A");
        var (_, document) = await BeamoServiceDefinition.TryGetOpenApiDocument(a.OpenApiPath);
        var portal = new WebClientCodeGenerator(document, "ts");
        var web = new WebClientCodeGenerator(document, "js");
        Assert.That(portal.GenerateClientCode(_root), Does.EndWith("AClient.ts"));
        Assert.That(web.GenerateClientCode(_root), Does.EndWith("AClient.js"));
    }

    [Test]
    public async Task RepeatDeployOnlyRewritesChangedClientBytes()
    {
        var a = Service("A");
        var clients = Extension("Portal", "A");
        WriteSpec(a.OpenApiPath, "A");
        var build = new DeploymentBuild(_manifest, new() { a });
        await build.GenerateClients();
        var client = Path.Combine(clients, "AClient.ts");
        var index = Path.Combine(clients, "types", "index.ts");
        var original = File.ReadAllBytes(client);
        var timestamp = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(client, timestamp);
        File.SetLastWriteTimeUtc(index, timestamp);
        await build.GenerateClients();
        Assert.That(File.GetLastWriteTimeUtc(client), Is.EqualTo(timestamp));
        Assert.That(File.GetLastWriteTimeUtc(index), Is.EqualTo(timestamp));

        File.WriteAllText(client, "// stale\n");
        File.Delete(index);
        await build.GenerateClients();
        Assert.That(File.ReadAllBytes(client), Is.EqualTo(original));
        Assert.That(File.ReadAllText(index), Does.Contain("AResult"));
    }

    [Test]
    public async Task MissingSpecLeavesSharedIndexAloneAndMalformedSpecStillFails()
    {
        var a = Service("A");
        var b = Service("B");
        var path = Extension("Both", "A", "B");
        WriteSpec(a.OpenApiPath, "A");
        WriteSpec(b.OpenApiPath, "B");
        var build = new DeploymentBuild(_manifest, new() { a, b });
        await build.GenerateClients();
        var files = Directory.GetFiles(path, "*.ts", SearchOption.AllDirectories).ToDictionary(f => f, File.ReadAllBytes);
        Assert.That(files, Has.Count.EqualTo(3));
        File.Delete(b.OpenApiPath);
        File.WriteAllText(a.OpenApiPath, File.ReadAllText(a.OpenApiPath).Replace("AResult", "ChangedResult"));
        var logger = new Mock<ILogger>();
        logger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        var saved = BeamableZLoggerProvider.LogContext.Value;
        try
        {
            BeamableZLoggerProvider.LogContext.Value = logger.Object;
            await build.GenerateClients();
            foreach (var (file, bytes) in files) Assert.That(File.ReadAllBytes(file), Is.EqualTo(bytes), file);
            var warnings = logger.Invocations.Where(i => i.Method.Name == "Log" && (LogLevel)i.Arguments[0] == LogLevel.Warning)
                .Select(i => i.Arguments[2].ToString()).ToList();
            Assert.That(warnings.Single(), Does.Contain("Both").And.Contain("B").And.Contain("pe-client"));
            WriteSpec(b.OpenApiPath, "B");
            logger.Invocations.Clear();
            await build.GenerateClients();
            Assert.That(logger.Invocations.Any(i => i.Method.Name == "Log" && (LogLevel)i.Arguments[0] == LogLevel.Warning), Is.False);
            Assert.That(File.ReadAllText(Path.Combine(path, "AClient.ts")), Does.Contain("Types.ChangedResult"));
            Assert.That(File.ReadAllText(Path.Combine(path, "types", "index.ts")), Does.Contain("ChangedResult").And.Contain("BResult"));
        }
        finally { BeamableZLoggerProvider.LogContext.Value = saved; }
        File.Delete(b.OpenApiPath);
        Assert.That((await BeamoServiceDefinition.ReloadFederationsData(b.OpenApiPath)).Federations, Is.Empty);
        File.WriteAllText(b.OpenApiPath, """{"openapi":"3.0.1","paths":{}}""");
        Assert.ThrowsAsync<OpenApiException>(() => build.GenerateClients());
    }
}
