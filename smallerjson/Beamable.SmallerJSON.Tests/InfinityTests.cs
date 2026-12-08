using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System.Text;

namespace Beamable.SmallerJSON.Tests;

// Ported from client/Packages/com.beamable/Tests/Editor/SmallerJSON/InfinityTests.cs.
// The Unity performance measurement in that file is covered by the benchmarks project instead.
public class InfinityTests
{
	[TestCase(double.PositiveInfinity, TestName = "infinity-throws")]
	[TestCase(double.NaN, TestName = "nan-throws")]
	[TestCase(double.NegativeInfinity, TestName = "infinity-neg-throws")]
	public void ThrowsException(double val)
	{
		Assert.Throws<CannotSerializeException>(() =>
		{
			var dict = new ArrayDict { ["x"] = val };
			Json.Serialize(dict, new StringBuilder());
		}, "Should be an exception");
	}

	[TestCase(double.MinValue, TestName = "min-is-fine")]
	[TestCase(double.MaxValue, TestName = "max-is-fine")]
	[TestCase(0, TestName = "zero-is-fine")]
	[TestCase(-32, TestName = "negatives-are-fine")]
	[TestCase(32, TestName = "positives-are-fine")]
	public void DoesntThrowException(double val)
	{
		var dict = new ArrayDict { ["x"] = val };
		Json.Serialize(dict, new StringBuilder());
	}
}
