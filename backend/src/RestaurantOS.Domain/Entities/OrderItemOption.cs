using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

// An instruction as it was when the dish was ordered. Prepared sides are order items of their own.
public class OrderItemOption
{
    public Guid OptionId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal Surcharge { get; private set; }
    public Allergen Allergens { get; private set; }
    public bool IsVariant { get; private set; }

    private OrderItemOption() { }

    internal OrderItemOption(ChosenOption chosen)
    {
        OptionId = chosen.Option.Id;
        Name = chosen.Option.Name!;
        Surcharge = chosen.Option.Surcharge;
        Allergens = chosen.Option.Allergens;
        IsVariant = chosen.Group.IsVariant;
    }
}
