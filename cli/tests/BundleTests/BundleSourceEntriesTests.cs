using cli.Services.Bundles;
using NUnit.Framework;
using System.IO;
using System.Linq;

namespace tests.BundleTests;

/// <summary>
/// What a component's source archive holds (<see cref="BundleBuild.SourceEntries"/>): its source, without
/// what a build or an install makes again, nor the override file a delivery writes.
/// </summary>
public class BundleSourceEntriesTests
{
	private string _root;

	[SetUp]
	public void SetUp()
	{
		_root = Path.Combine(Path.GetTempPath(), "beam-source-entries-" + Path.GetRandomFileName());
		foreach (var file in new[]
		         {
			         "package.json", "src/main.tsx", "src/assets/logo.svg", "assets/index.js", "assets/metadata.json",
			         "node_modules/react/index.js", BundleBuild.OVERRIDE_FILE_NAME,
		         })
		{
			var path = Path.Combine(_root, file);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path, file);
		}
	}

	[TearDown]
	public void TearDown() => Directory.Delete(_root, true);

	private string[] Entries(bool portalExtension) =>
		BundleBuild.SourceEntries(_root, portalExtension).Select(e => e.relative).ToArray();

	[Test]
	public void PortalExtension_LeavesOutItsBuildOutput()
	{
		Assert.That(Entries(portalExtension: true), Is.EqualTo(new[] { "package.json", "src/assets/logo.svg", "src/main.tsx" }));
	}

	[Test]
	public void Service_KeepsAnAssetsFolder()
	{
		Assert.That(Entries(portalExtension: false),
			Is.EqualTo(new[] { "assets/index.js", "assets/metadata.json", "package.json", "src/assets/logo.svg", "src/main.tsx" }));
	}
}
