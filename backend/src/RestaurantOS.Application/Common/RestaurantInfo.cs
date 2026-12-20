namespace RestaurantOS.Application.Common;

// Printed at the top of every receipt.
public class RestaurantInfo
{
    public const string SectionName = "Restaurant";

    public string Name { get; init; } = "RestaurantOS";
    public string[] Address { get; init; } = [];
}
