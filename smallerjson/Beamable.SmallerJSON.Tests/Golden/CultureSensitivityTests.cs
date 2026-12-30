using Beamable.Serialization.SmallerJSON;
using NUnit.Framework;
using System.Text;

namespace Beamable.SmallerJSON.Tests.Golden;

/// <summary>
/// Records where the result depends on the culture of the current thread, and where it does not.
/// "pl-PL" writes a decimal comma, which is what makes the difference visible.
/// </summary>
public class CultureSensitivityTests
{
	public class HoldsText
	{
		public string text;
	}

	public class HoldsDouble
	{
		public double number;
	}

	[Test]
	[SetCulture("pl-PL")]
	public void ParsingNumbers_DoesNotDependOnCulture()
	{
		Assert.AreEqual(1.5d, Json.Deserialize("1.5"));
		Assert.AreEqual(1.5d, Json.Deserialize(Encoding.UTF8.GetBytes("1.5")));
		Assert.AreEqual(1.5d, Json.Deserialize<double>("1.5"));
		Assert.AreEqual(1.5f, Json.Deserialize<float>("1.5"));
	}

	[Test]
	[SetCulture("pl-PL")]
	public void WritingNumbers_DoesNotDependOnCulture()
	{
		Assert.AreEqual("[1.5,2.5,3.5]", Json.Serialize(new object[] { 1.5d, 2.5f, 3.5m }, new StringBuilder()));
	}

	[Test]
	[SetCulture("pl-PL")]
	public void NumberIntoStringField_UsesCurrentCulture()
	{
		// a JSON number read into a string field is written with the decimal mark of the culture.
		Assert.AreEqual("1,5", Json.Deserialize<HoldsText>("{\"text\":1.5}").text);
	}

	[Test]
	[SetCulture("pl-PL")]
	public void StringIntoNumberField_UsesCurrentCulture()
	{
		// a JSON string read into a number field is parsed with the culture: "1,5" works here,
		// and "1.5" does not.
		Assert.AreEqual(1.5d, Json.Deserialize<HoldsDouble>("{\"number\":\"1,5\"}").number);
		Assert.Throws<System.FormatException>(() => Json.Deserialize<HoldsDouble>("{\"number\":\"1.5\"}"));
	}
}
