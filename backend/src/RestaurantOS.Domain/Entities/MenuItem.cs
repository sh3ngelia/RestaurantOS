using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class MenuItem : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public decimal Price { get; private set; }
    public Guid CategoryId { get; private set; }
    public MenuCategory Category { get; private set; } = null!;
    public Guid StationId { get; private set; }
    public Station Station { get; private set; } = null!;
    public bool IsAvailable { get; private set; }
    public int PreparationTimeInMinutes { get; private set; }
    public Allergen Allergens { get; private set; }

    // Stays null when it was not loaded, so a required choice can't be skipped because of a missing Include.
    private List<OptionGroup>? _optionGroups;

    public IReadOnlyList<OptionGroup> OptionGroups =>
        LoadedOptionGroups.OrderBy(g => g.DisplayOrder).ThenBy(g => g.Name, StringComparer.Ordinal).ToList();

    private List<OptionGroup> LoadedOptionGroups =>
        _optionGroups ?? throw new InvalidOperationException($"Menu item '{Name}' was loaded without its option groups.");

    private MenuItem() { } 

    public MenuItem(
        string name,
        string? description,
        decimal price,
        Guid categoryId,
        Guid stationId,
        int preparationTimeInMinutes,
        Allergen allergens = Allergen.None)
    {
        Validate(name, price, stationId, preparationTimeInMinutes);

        Name = name;
        Description = description;
        Price = price;
        CategoryId = categoryId;
        StationId = stationId;
        PreparationTimeInMinutes = preparationTimeInMinutes;
        Allergens = allergens;
        IsAvailable = true;
        _optionGroups = [];
    }

    public void Update(
        string name,
        string? description,
        decimal price,
        Guid categoryId,
        Guid stationId,
        int preparationTimeInMinutes,
        Allergen allergens = Allergen.None)
    {
        Validate(name, price, stationId, preparationTimeInMinutes);

        Name = name;
        Description = description;
        Price = price;
        CategoryId = categoryId;
        StationId = stationId;
        PreparationTimeInMinutes = preparationTimeInMinutes;
        Allergens = allergens;
        MarkAsUpdated();
    }

    public void ChangePrice(decimal newPrice)
    {
        ValidatePrice(newPrice);
        Price = newPrice;
        MarkAsUpdated();
    }

    public void MakeAvailable()
    {
        if (IsAvailable)
            throw new DomainException("Menu item is already available");
        IsAvailable = true;
        MarkAsUpdated();
    }

    public void MakeUnavailable()
    {
        if (!IsAvailable)
            throw new DomainException("Menu item is already unavailable");
        IsAvailable = false;
        MarkAsUpdated();
    }

    public void ChangeCategory(Guid newCategoryId)
    {
        if (CategoryId == newCategoryId)
            throw new DomainException("Menu item already belongs to this category");
        CategoryId = newCategoryId;
        MarkAsUpdated();
    }

    public void SetOptionGroups(IReadOnlyCollection<OptionGroup> groups)
    {
        LoadedOptionGroups.RemoveAll(g => !groups.Contains(g));
        LoadedOptionGroups.AddRange(groups.Distinct().Except(LoadedOptionGroups).ToList());
        MarkAsUpdated();
    }

    // In the order they are printed. Throws when a group gets too few or too many choices.
    public IReadOnlyList<ChosenOption> ChooseOptions(IReadOnlyCollection<Guid> optionIds)
    {
        var groups = OptionGroups;

        if (optionIds.Except(groups.SelectMany(g => g.Options).Select(o => o.Id)).Any())
            throw new DomainException($"The options of {Name} have changed on the menu. Choose them again.");

        return groups.SelectMany(g => g.Choose(optionIds, Name)).ToList();
    }

    private static void Validate(string name, decimal price, Guid stationId, int preparationTimeInMinutes)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Name cannot be empty");
        ValidatePrice(price);
        if (stationId == Guid.Empty)
            throw new DomainException("Station is required");
        if (preparationTimeInMinutes <= 0)
            throw new DomainException("Preparation time must be greater than zero");
    }

    private static void ValidatePrice(decimal price)
    {
        if (price <= 0)
            throw new DomainException("Price must be greater than zero");
    }
}