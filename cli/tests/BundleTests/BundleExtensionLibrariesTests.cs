using cli;
using cli.Services.Bundles;
using NUnit.Framework;
using System;
using System.IO;
using System.Linq;
using System.Text;

namespace tests.BundleTests;

/// <summary>
/// A portal extension's source carries the <c>file:</c> libraries it builds with
/// (<see cref="BundleBuild.PortalExtensionSource"/>), pointed at where they are in the archive.
/// </summary>
public class BundleExtensionLibrariesTests
{
	private string _repo;
	private string Extension => Path.Combine(_repo, "bundles", "features", "timers");

	private const string ExtensionPackage = """
	                                        {
	                                          "name": "timers",
	                                          "dependencies": {
	                                            "portal-dev": "file:../../../libs/portal-dev",
	                                            "react": "^19.0.0"
	                                          }
	                                        }
	                                        """;

	private const string ExtensionLock = """
	                                     {
	                                       "packages": {
	                                         "": { "dependencies": { "portal-dev": "file:../../../libs/portal-dev" } },
	                                         "../../../libs/portal-dev": { "devDependencies": { "portal-ui": "file:../portal-ui" } },
	                                         "node_modules/portal-dev": { "resolved": "../../../libs/portal-dev", "link": true }
	                                       }
	                                     }
	                                     """;

	private const string DevPackage = """{ "name": "portal-dev", "devDependencies": { "portal-ui": "file:../portal-ui" } }""";

	[SetUp]
	public void SetUp()
	{
		_repo = Path.Combine(Path.GetTempPath(), "beam-extension-libs-" + Path.GetRandomFileName());
		Write("bundles/features/timers/package.json", ExtensionPackage);
		Write("bundles/features/timers/package-lock.json", ExtensionLock);
		Write("bundles/features/timers/src/App.tsx", "app");
		Write("bundles/features/timers/assets/index.js", "built");
		Write("libs/portal-dev/package.json", DevPackage);
		Write("libs/portal-dev/src/index.ts", "dev");
		Write("libs/portal-ui/package.json", """{ "name": "portal-ui" }""");
		Write("libs/portal-ui/src/index.ts", "ui");
		Write("libs/portal-ui/node_modules/antlr4/index.js", "dep");
		Write("libs/unused/package.json", """{ "name": "unused" }""");
	}

	[TearDown]
	public void TearDown() => Directory.Delete(_repo, true);

	private void Write(string relative, string text)
	{
		var path = Path.Combine(_repo, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);
	}

	private static string Text(BundleBuild.SourceFile file) =>
		file.content != null ? Encoding.UTF8.GetString(file.content) : File.ReadAllText(file.path);

	[Test]
	public void CarriesTheLibrariesItLinks_AndTheLibrariesTheyLink()
	{
		var files = BundleBuild.PortalExtensionSource(Extension);

		Assert.That(files.Select(f => f.relative), Is.EqualTo(new[]
		{
			"beam-libs/portal-dev/package.json", "beam-libs/portal-dev/src/index.ts",
			"beam-libs/portal-ui/package.json", "beam-libs/portal-ui/src/index.ts",
			"package-lock.json", "package.json", "src/App.tsx",
		}));
	}

	[Test]
	public void PointsTheExtensionAtTheLibrariesItCarries()
	{
		var files = BundleBuild.PortalExtensionSource(Extension).ToDictionary(f => f.relative);

		Assert.That(Text(files["package.json"]), Is.EqualTo(ExtensionPackage.Replace("../../../libs/portal-dev", "beam-libs/portal-dev")));
		Assert.That(Text(files["package-lock.json"]), Is.EqualTo(ExtensionLock.Replace("../../../libs/portal-dev", "beam-libs/portal-dev")));
		Assert.That(files["package.json"].length, Is.EqualTo(files["package.json"].content.Length));
	}

	[Test]
	public void LeavesSiblingLinksBetweenLibrariesAsTheyAre()
	{
		var dev = BundleBuild.PortalExtensionSource(Extension).Single(f => f.relative == "beam-libs/portal-dev/package.json");

		Assert.That(dev.content, Is.Null);
		Assert.That(Text(dev), Is.EqualTo(DevPackage));
	}

	[Test]
	public void AnAbsoluteLibraryPath_PointsAtTheLibraryItCarries()
	{
		var absolute = Path.Combine(_repo, "libs", "portal-dev").Replace(Path.DirectorySeparatorChar, '/');
		Write("bundles/features/timers/package.json", $$"""{ "dependencies": { "portal-dev": "file:{{absolute}}" } }""");

		var package = BundleBuild.PortalExtensionSource(Extension).Single(f => f.relative == "package.json");

		Assert.That(Text(package), Is.EqualTo("""{ "dependencies": { "portal-dev": "file:beam-libs/portal-dev" } }"""));
	}

	[Test]
	public void ALibraryPathWithBackslashes_PointsAtTheLibraryItCarries()
	{
		// A backslash separates folders only on Windows; elsewhere it is part of a name.
		if (!OperatingSystem.IsWindows())
			Assert.Ignore("Windows paths");
		Write("bundles/features/timers/package.json", """{ "dependencies": { "portal-dev": "file:..\\..\\..\\libs\\portal-dev" } }""");

		var package = BundleBuild.PortalExtensionSource(Extension).Single(f => f.relative == "package.json");

		Assert.That(Text(package), Is.EqualTo("""{ "dependencies": { "portal-dev": "file:beam-libs/portal-dev" } }"""));
	}

	[Test]
	public void WithoutFileLibraries_IsItsOwnFilesUnchanged()
	{
		Write("bundles/features/timers/package.json", """{ "name": "timers" }""");

		var files = BundleBuild.PortalExtensionSource(Extension);

		Assert.That(files.Select(f => f.relative), Is.EqualTo(new[] { "package-lock.json", "package.json", "src/App.tsx" }));
		Assert.That(files.All(f => f.content == null));
	}

	[Test]
	public void AMissingLibrary_SaysWhichOne()
	{
		Directory.Delete(Path.Combine(_repo, "libs", "portal-ui"), true);

		var error = Assert.Throws<CliException>(() => BundleBuild.PortalExtensionSource(Extension));
		Assert.That(error.Message, Does.Contain("file:../portal-ui"));
	}
}
