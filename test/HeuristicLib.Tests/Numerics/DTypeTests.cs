namespace HEAL.HeuristicLib.Tests.Numerics;

public sealed class DTypeTests
{
    [Fact]
    public void EveryListedType_HasItsOwnElementType()
    {
        DType[] types =
        [
            DType.Of<double>(), DType.Of<float>(), DType.Of<decimal>(), DType.Of<int>(),
            DType.Of<long>(), DType.Of<bool>(), DType.Of<string>(), DType.Of<DateTime>()
        ];

        types.ShouldBe(
        [
            DType.Float64, DType.Float32, DType.Decimal, DType.Int32,
            DType.Int64, DType.Boolean, DType.String, DType.DateTime
        ]);
        types.ShouldBe(Enum.GetValues<DType>().Where(type => type != DType.Category), ignoreOrder: true);
        default(DType).ShouldBe(DType.Float64);
        Enum.GetValues<DType>()[^1].ShouldBe(DType.Category);
    }

    [Fact]
    public void IsSupported_AcceptsOnlyListedTypes()
    {
        DType.IsSupported<double>().ShouldBeTrue();
        DType.IsSupported<string>().ShouldBeTrue();
        DType.IsSupported<Guid>().ShouldBeFalse();
        DType.IsSupported<uint>().ShouldBeFalse();
        DType.IsSupported<Version>().ShouldBeFalse();
    }

    [Fact]
    public void Of_NamesTheTypeAndTheAllowedOnes()
    {
        var message = Should.Throw<NotSupportedException>(() => DType.Of<Guid>()).Message;

        message.ShouldBe("Guid is not an element type. Use one of Float64, Float32, Decimal, Int32, Int64, Boolean, String, DateTime.");
    }
}
