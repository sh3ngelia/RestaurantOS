using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class MenuCategory : BaseEntity
{
    public string Name { get; private set; }
    public string? Description { get; private set; }
    public int DisplayOrder { get; private set; }
    public bool IsActive { get; private set; }
    public VatRate VatRate { get; private set; }
    public Course DefaultCourse { get; private set; }

    private MenuCategory() { }
    public MenuCategory(string name, string? description, int displayOrder, VatRate vatRate, Course defaultCourse)
    {
        Validate(name, displayOrder, vatRate, defaultCourse);
        Name = name;
        Description = description;
        DisplayOrder = displayOrder;
        VatRate = vatRate;
        DefaultCourse = defaultCourse;
        IsActive = true;
    }

    public void Update(string name, string? description, int displayOrder, VatRate vatRate, Course defaultCourse)
    {
        Validate(name, displayOrder, vatRate, defaultCourse);
        Name = name;
        Description = description;
        DisplayOrder = displayOrder;
        VatRate = vatRate;
        DefaultCourse = defaultCourse;
        MarkAsUpdated();
    }

    public void Activate()
    {
        if (IsActive)
            throw new DomainException("Menu category is already active");
        IsActive = true;
        MarkAsUpdated();
    }

    public void Deactivate()
    {
        if (!IsActive)
            throw new DomainException("Menu category is already inactive");
        IsActive = false;
        MarkAsUpdated();
    } 
    
    private static void Validate(string name, int displayOrder, VatRate vatRate, Course defaultCourse)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Name cannot be empty");
        if (displayOrder < 0)
            throw new DomainException("Display order must be non-negative");
        if (!Enum.IsDefined(vatRate))
            throw new DomainException("Unknown VAT rate");
        if (!Enum.IsDefined(defaultCourse))
            throw new DomainException("Unknown course");
    }

}
