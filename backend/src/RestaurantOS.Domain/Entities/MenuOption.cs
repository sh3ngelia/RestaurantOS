using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

// Either an instruction made together with the dish, or a prepared side that points to a menu item.
public class MenuOption : BaseEntity
{
    public Guid OptionGroupId { get; private set; }
    public int DisplayOrder { get; private set; }
    public decimal Surcharge { get; private set; }

    // Only for instructions: a side has the name and allergens of its menu item.
    public string? Name { get; private set; }
    public Allergen Allergens { get; private set; }

    public Guid? SideId { get; private set; }
    public MenuItem? Side { get; private set; }

    private MenuOption() { }

    internal MenuOption(Guid optionGroupId, OptionDetails details, int displayOrder)
    {
        OptionGroupId = optionGroupId;
        Change(details, displayOrder);
    }

    public bool IsSide => SideId.HasValue;

    internal void Update(OptionDetails details, int displayOrder)
    {
        Change(details, displayOrder);
        MarkAsUpdated();
    }

    private void Change(OptionDetails details, int displayOrder)
    {
        if (!details.SideId.HasValue && string.IsNullOrWhiteSpace(details.Name))
            throw new DomainException("An option needs a name");
        if (details.Surcharge < 0)
            throw new DomainException("A surcharge cannot be negative");
        if (decimal.Round(details.Surcharge, 2) != details.Surcharge)
            throw new DomainException("A surcharge must be in whole cents");

        SideId = details.SideId;
        Name = IsSide ? null : details.Name!.Trim();
        Allergens = IsSide ? Allergen.None : details.Allergens;
        Surcharge = details.Surcharge;
        DisplayOrder = displayOrder;
    }
}
