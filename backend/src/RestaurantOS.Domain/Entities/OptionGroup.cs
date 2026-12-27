using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class OptionGroup : BaseEntity
{
    public string Name { get; private set; } = string.Empty;
    public int MinChoices { get; private set; }
    public int MaxChoices { get; private set; }
    public int DisplayOrder { get; private set; }

    private readonly List<MenuOption> _options = new();
    public IReadOnlyList<MenuOption> Options => _options.OrderBy(o => o.DisplayOrder).ToList();

    private readonly List<MenuItem> _menuItems = new();
    public IReadOnlyCollection<MenuItem> MenuItems => _menuItems.AsReadOnly();

    private OptionGroup() { }

    public OptionGroup(string name, int minChoices, int maxChoices, int displayOrder, IReadOnlyList<OptionDetails> options)
    {
        Change(name, minChoices, maxChoices, displayOrder, options);
    }

    public bool IsRequired => MinChoices > 0;

    // Exactly one answer, such as the doneness: the kitchen counts these apart.
    public bool IsVariant => MinChoices == 1 && MaxChoices == 1;

    public void Update(string name, int minChoices, int maxChoices, int displayOrder, IReadOnlyList<OptionDetails> options)
    {
        Change(name, minChoices, maxChoices, displayOrder, options);
        MarkAsUpdated();
    }

    internal IReadOnlyList<ChosenOption> Choose(IReadOnlyCollection<Guid> optionIds, string dishName)
    {
        var chosen = Options.Where(o => optionIds.Contains(o.Id)).Select(o => new ChosenOption(this, o)).ToList();

        if (chosen.Count < MinChoices)
            throw new DomainException($"{dishName}: choose {(MinChoices == MaxChoices ? "" : "at least ")}{MinChoices} for {Name}.");
        if (chosen.Count > MaxChoices)
            throw new DomainException($"{dishName}: choose at most {MaxChoices} for {Name}.");

        return chosen;
    }

    private void Change(string name, int minChoices, int maxChoices, int displayOrder, IReadOnlyList<OptionDetails> options)
    {
        Validate(name, minChoices, maxChoices, displayOrder, options);

        Name = name.Trim();
        MinChoices = minChoices;
        MaxChoices = maxChoices;
        DisplayOrder = displayOrder;

        // Options that stay keep their id: open orders remember which ones were picked.
        var kept = _options.ToDictionary(o => o.Id);
        _options.Clear();
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i].Id is { } id && kept.TryGetValue(id, out var option))
                option.Update(options[i], i + 1);
            else
                option = new MenuOption(Id, options[i], i + 1);

            _options.Add(option);
        }
    }

    private static void Validate(string name, int minChoices, int maxChoices, int displayOrder, IReadOnlyList<OptionDetails> options)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Name cannot be empty");
        if (minChoices < 0)
            throw new DomainException("The minimum number of choices cannot be negative");
        if (maxChoices < 1)
            throw new DomainException("At least one choice must be allowed");
        if (minChoices > maxChoices)
            throw new DomainException("The minimum number of choices cannot be higher than the maximum");
        if (displayOrder < 0)
            throw new DomainException("Display order must be non-negative");
        if (options.Count < Math.Max(1, minChoices))
            throw new DomainException($"The group needs at least {Math.Max(1, minChoices)} option(s)");

        var sides = options.Where(o => o.SideId.HasValue).Select(o => o.SideId).ToList();
        var names = options.Where(o => !o.SideId.HasValue).Select(o => o.Name?.Trim().ToLowerInvariant()).ToList();
        if (sides.Distinct().Count() < sides.Count || names.Distinct().Count() < names.Count)
            throw new DomainException("The same option can only be in a group once");
    }
}

// Id is set for an option that is already in the group. SideId makes it a prepared side, which has no name or allergens of its own.
public record OptionDetails(Guid? Id, string? Name, decimal Surcharge, Allergen Allergens = Allergen.None, Guid? SideId = null);

public record ChosenOption(OptionGroup Group, MenuOption Option);
