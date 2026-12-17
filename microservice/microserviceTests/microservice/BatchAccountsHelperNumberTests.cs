using Beamable.Serialization;
using Beamable.Serialization.SmallerJSON;
using Beamable.Server.Api;
using NUnit.Framework;
using System.Globalization;

namespace microserviceTests.microservice;

/// <summary>
/// A stat value that comes out of parsed JSON keeps the type the stats API takes for it.
/// </summary>
[TestFixture]
public class BatchAccountsHelperNumberTests
{
    [TestCase("9223372036854775808", 9223372036854775808d)]
    [TestCase("18446744073709551615", 18446744073709551615d)]
    [TestCase("18446744073709551616", 18446744073709551616d)]
    [TestCase("0.5", 0.5)]
    public void ANumberThatIsNotALong_IsSentAsADouble(string json, double expected)
    {
        // a whole number above long.MaxValue is a ulong in the tree; it was a double before, and is sent as one.
        var criteria = BatchAccountsHelper.Eq("stat", Json.Deserialize(json));

        Assert.That(criteria.value.DoubleValue.HasValue, Is.True);
        Assert.That(criteria.value.DoubleValue.Value, Is.EqualTo(expected));
        Assert.That(criteria.value.IntValue?.HasValue ?? false, Is.False);
    }

    [TestCase("9223372036854775807", long.MaxValue)]
    [TestCase("-9223372036854775808", long.MinValue)]
    [TestCase("7", 7L)]
    public void AWholeNumberThatFitsALong_IsSentAsOne(string json, long expected)
    {
        var criteria = BatchAccountsHelper.Eq("stat", Json.Deserialize(json));

        Assert.That(criteria.value.IntValue.Value, Is.EqualTo(expected));
        Assert.That(criteria.value.DoubleValue?.HasValue ?? false, Is.False);
    }

    // The parser makes a ulong only above long.MaxValue, but a caller can pass any ulong. One that fits a
    // long is a whole number like any other. Sent as a double, 2^53 + 1 would be 2^53: the filter would
    // match other accounts.
    [TestCase(0UL)]
    [TestCase(9007199254740992UL)]
    [TestCase(9007199254740993UL)]
    [TestCase(9223372036854775807UL)]
    public void AUlongThatFitsALong_IsSentAsAWholeNumber(ulong value)
    {
        var criteria = BatchAccountsHelper.Eq("stat", value);

        Assert.That(criteria.value.IntValue.Value, Is.EqualTo((long)value));
        Assert.That(criteria.value.DoubleValue?.HasValue ?? false, Is.False);
        Assert.That(criteria.value.ToJson(), Is.EqualTo(value.ToString(CultureInfo.InvariantCulture)));
        Assert.That(JsonSerializable.ToJson(criteria), Does.Contain("\"value\":" + value.ToString(CultureInfo.InvariantCulture)));
    }

    [Test]
    public void TwoUlongsNextToEachOther_AreTwoValuesOfAFilter()
    {
        // the case of the review: both came out as 9007199254740992.
        var criteria = BatchAccountsHelper.In("stat", 9007199254740992UL, 9007199254740993UL);

        Assert.That(criteria.value.ToJson(), Is.EqualTo("[9007199254740992,9007199254740993]"));
        Assert.That(JsonSerializable.ToJson(criteria), Does.Contain("\"value\":[9007199254740992,9007199254740993]"));

        var notIn = BatchAccountsHelper.Nin("stat", 9007199254740993UL, 9223372036854775808UL);
        Assert.That(notIn.value.ArrayValue.Value[0].IntValue.Value, Is.EqualTo(9007199254740993L));
        Assert.That(notIn.value.ArrayValue.Value[1].DoubleValue.Value, Is.EqualTo(9223372036854775808d));
    }

    [TestCase(9223372036854775808UL)]
    [TestCase(18446744073709551615UL)]
    public void AUlongAboveTheLargestLong_IsSentAsADouble(ulong value)
    {
        // IntValue cannot hold it. This is what the same number gives when it comes out of parsed JSON.
        var criteria = BatchAccountsHelper.Eq("stat", value);

        Assert.That(criteria.value.DoubleValue.Value, Is.EqualTo((double)value));
        Assert.That(criteria.value.IntValue?.HasValue ?? false, Is.False);
    }
}
