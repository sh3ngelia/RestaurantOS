using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

// Tips are shared between front of house, kitchen and bar. The shares are whole percentages.
public class TipPool : BaseEntity
{
    public const int DefaultServicePercent = 60;
    public const int DefaultKitchenPercent = 30;
    public const int DefaultBarPercent = 10;

    public int ServicePercent { get; private set; }
    public int KitchenPercent { get; private set; }
    public int BarPercent { get; private set; }

    private TipPool() { }

    public TipPool(int servicePercent, int kitchenPercent, int barPercent)
    {
        ValidateShares(servicePercent, kitchenPercent, barPercent);

        ServicePercent = servicePercent;
        KitchenPercent = kitchenPercent;
        BarPercent = barPercent;
    }

    public static TipPool WithDefaultShares() => new(DefaultServicePercent, DefaultKitchenPercent, DefaultBarPercent);

    public static TipGroup? GroupOf(UserRole role) => role switch
    {
        UserRole.Waiter or UserRole.Host => TipGroup.Service,
        UserRole.Kitchen => TipGroup.Kitchen,
        UserRole.Bar => TipGroup.Bar,
        _ => null
    };

    public int ShareOf(TipGroup group) => group switch
    {
        TipGroup.Service => ServicePercent,
        TipGroup.Kitchen => KitchenPercent,
        TipGroup.Bar => BarPercent,
        _ => throw new DomainException("Unknown tip group")
    };

    public void ChangeShares(int servicePercent, int kitchenPercent, int barPercent)
    {
        ValidateShares(servicePercent, kitchenPercent, barPercent);

        ServicePercent = servicePercent;
        KitchenPercent = kitchenPercent;
        BarPercent = barPercent;
        MarkAsUpdated();
    }

    // Split by the group shares, then equally inside each group. A group nobody worked in
    // passes its share to the other groups in proportion to their shares.
    public IReadOnlyList<TipShare> Split(decimal total, IReadOnlyList<TipRecipient> recipients)
    {
        if (total < 0)
            throw new DomainException("Tips cannot be negative");

        var groups = recipients
            .DistinctBy(r => r.UserId)
            .GroupBy(r => r.Group)
            .Where(g => ShareOf(g.Key) > 0)
            .OrderBy(g => g.Key)
            .ToList();

        if (total == 0 || groups.Count == 0)
            return [];

        var groupAmounts = Allocate(total, groups.Select(g => (decimal)ShareOf(g.Key)).ToList());
        var shares = new List<TipShare>();

        for (var i = 0; i < groups.Count; i++)
        {
            var people = groups[i].ToList();
            var personAmounts = Allocate(groupAmounts[i], people.Select(_ => 1m).ToList());
            shares.AddRange(people.Select((person, j) => new TipShare(person.UserId, person.Group, personAmounts[j])));
        }

        return shares;
    }

    // Every part is cut down to whole cents and the first part takes what is left,
    // so the parts always add up to the total.
    private static List<decimal> Allocate(decimal total, IReadOnlyList<decimal> weights)
    {
        var weightSum = weights.Sum();
        var parts = weights.Select(w => Math.Floor(total * w / weightSum * 100) / 100).ToList();
        parts[0] += total - parts.Sum();
        return parts;
    }

    private static void ValidateShares(int servicePercent, int kitchenPercent, int barPercent)
    {
        if (servicePercent < 0 || kitchenPercent < 0 || barPercent < 0)
            throw new DomainException("Tip shares cannot be negative");
        if (servicePercent + kitchenPercent + barPercent != 100)
            throw new DomainException("Tip shares must add up to 100%");
    }
}

public record TipRecipient(Guid UserId, TipGroup Group);

public record TipShare(Guid UserId, TipGroup Group, decimal Amount);
