using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Common;

// Receipts mark each line with the letter of its rate and list the rates below the total.
public static class VatLetters
{
    public static string Letter(this VatRate rate) => rate switch
    {
        VatRate.Reduced => "A",
        VatRate.Standard => "B",
        _ => "?"
    };
}
