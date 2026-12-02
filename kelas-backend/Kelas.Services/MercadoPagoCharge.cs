using Kelas.Domain.Exceptions;

namespace Kelas.Services;

public static class MercadoPagoCharge
{
    public static void ValidateRate(decimal rate)
    {
        if (rate < 0 || rate >= 100)
            throw new BusinessException("La comisión de Mercado Pago debe ser mayor o igual a 0% y menor a 100%.");
    }

    public static (decimal GrossIncome, decimal Commission, decimal NetCollected) Calculate(
        decimal discountedSubtotal, decimal shipping, decimal rate)
    {
        var netProducts = RoundMoney(discountedSubtotal);
        var grossProducts = RoundMoney(netProducts / ((100m - rate) / 100m));
        // The difference assigns the rounding cent to the commission and preserves the target net.
        return (grossProducts + shipping, grossProducts - netProducts, netProducts + shipping);
    }

    private static decimal RoundMoney(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);
}
