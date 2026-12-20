using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Billing;

// Menu prices are gross. Since 1 January 2026 food in restaurants is taxed at 7%, drinks at 19%.
public static class Vat
{
    public const decimal ReducedPercent = 7m;
    public const decimal StandardPercent = 19m;

    public static decimal PercentOf(VatRate rate) => rate switch
    {
        VatRate.Reduced => ReducedPercent,
        VatRate.Standard => StandardPercent,
        _ => throw new DomainException("Unknown VAT rate")
    };

    public static IReadOnlyList<VatLine> Breakdown(IEnumerable<(VatRate Rate, decimal Percent, decimal Gross)> amounts) =>
        amounts
            .GroupBy(a => (a.Rate, a.Percent))
            .OrderBy(g => g.Key.Rate)
            .Select(g => VatLine.FromGross(g.Key.Rate, g.Key.Percent, g.Sum(a => a.Gross)))
            .ToList();
}

public record VatLine(VatRate Rate, decimal Percent, decimal Net, decimal VatAmount, decimal Gross)
{
    // Rounded once per rate group, not per item.
    public static VatLine FromGross(VatRate rate, decimal percent, decimal gross)
    {
        var vat = Math.Round(gross * percent / (100 + percent), 2, MidpointRounding.AwayFromZero);
        return new VatLine(rate, percent, gross - vat, vat, gross);
    }
}
