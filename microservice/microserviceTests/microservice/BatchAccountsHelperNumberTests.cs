using Beamable.Serialization.SmallerJSON;
using Beamable.Server.Api;
using NUnit.Framework;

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
}
