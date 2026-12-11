using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System.Reflection;
using System.Runtime.Versioning;

namespace Beamable.SmallerJSON.Tests;

/// <summary>
/// The library ships two builds. These tests fail when a test run is not using the build it was
/// asked to use, so that "both modes pass" cannot mean "the same mode passed twice".
/// </summary>
public class BuildFlavorTests
{
#if SMALLERJSON_NETSTANDARD
	private const string EXPECTED_BUILD = "portable";
	private const string EXPECTED_FRAMEWORK = ".NETStandard,Version=v2.0";
#else
	private const string EXPECTED_BUILD = "modern";
	private const string EXPECTED_FRAMEWORK = ".NETCoreApp,Version=v8.0";
#endif

	[Test]
	public void TheLibraryIsTheBuildThisRunAskedFor()
	{
		var framework = typeof(Json).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
		Assert.AreEqual(EXPECTED_FRAMEWORK, framework);
		Assert.AreEqual(EXPECTED_BUILD, JsonScan.Build);
	}
}
