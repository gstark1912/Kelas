using Kelas.Domain.Exceptions;
using Kelas.Services;
using Xunit;

namespace Kelas.Tests.Services;

public class ChannelChargeTests
{
    [Fact]
    public void CalculatesGrossAndNetWithShippingOutsideCommission()
    {
        Assert.Equal((56400m, 10000m, 46400m), ChannelCharge.Calculate(40000m, 6400m, 20m));
        Assert.Equal((48139.12m, 5739.13m, 42399.99m), ChannelCharge.Calculate(35999.987m, 6400m, 13.75m));
        Assert.Equal((46400m, 0m, 46400m), ChannelCharge.Calculate(40000m, 6400m, 0m));
        Assert.Equal((4000006400m, 3999960000m, 46400m), ChannelCharge.Calculate(40000m, 6400m, 99.999m));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    [InlineData(101)]
    public void RejectsInvalidRates(int rate)
    {
        Assert.Throws<BusinessException>(() => ChannelCharge.ValidateRate(rate));
    }
}
