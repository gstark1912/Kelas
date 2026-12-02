using Kelas.Domain.Exceptions;
using Kelas.Services;
using Xunit;

namespace Kelas.Tests.Services;

public class MercadoPagoChargeTests
{
    [Fact]
    public void CalculatesGrossAndNetWithShippingOutsideCommission()
    {
        Assert.Equal((56400m, 10000m, 46400m), MercadoPagoCharge.Calculate(40000m, 6400m, 20m));
        Assert.Equal((48139.12m, 5739.13m, 42399.99m), MercadoPagoCharge.Calculate(35999.987m, 6400m, 13.75m));
        Assert.Equal((46400m, 0m, 46400m), MercadoPagoCharge.Calculate(40000m, 6400m, 0m));
        Assert.Equal((4000006400m, 3999960000m, 46400m), MercadoPagoCharge.Calculate(40000m, 6400m, 99.999m));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    [InlineData(101)]
    public void RejectsInvalidRates(int rate)
    {
        Assert.Throws<BusinessException>(() => MercadoPagoCharge.ValidateRate(rate));
    }
}
