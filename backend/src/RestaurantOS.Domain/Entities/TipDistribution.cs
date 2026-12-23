using System.Globalization;
using RestaurantOS.Domain.Common;

namespace RestaurantOS.Domain.Entities;

// How one day's tips were handed out. It never changes: a manager reopens the day and it is saved again.
public class TipDistribution : BaseEntity
{
    public DateOnly Date { get; private set; }
    public decimal Total { get; private set; }
    public Guid SavedByUserId { get; private set; }
    public string SavedByName { get; private set; } = string.Empty;
    public DateTime SavedAt { get; private set; }

    private readonly List<TipDistributionLine> _lines = new();
    public IReadOnlyCollection<TipDistributionLine> Lines => _lines.AsReadOnly();

    private TipDistribution() { }

    public TipDistribution(
        DateOnly date,
        decimal total,
        TipPool pool,
        IReadOnlyList<StaffTip> staff,
        Guid savedByUserId,
        string savedByName,
        DateTime utcNow)
    {
        if (total <= 0)
            throw new DomainException("There are no tips to distribute on this day.");

        if (staff.Count == 0)
            throw new DomainException("Choose who worked before saving the tips.");

        if (staff.DistinctBy(s => s.UserId).Count() != staff.Count)
            throw new DomainException("Each person can only be listed once.");

        if (staff.Any(s => s.Amount < 0 || s.Amount != Math.Round(s.Amount, 2)))
            throw new DomainException("Tip amounts must be zero or more, in whole cents.");

        var assigned = staff.Sum(s => s.Amount);
        if (assigned != total)
            throw new DomainException($"The amounts add up to {Money(assigned)}, but the tips of this day are {Money(total)}.");

        Date = date;
        Total = total;
        SavedByUserId = savedByUserId;
        SavedByName = savedByName;
        SavedAt = utcNow;

        var proposal = pool
            .Split(total, staff.Select(s => new TipRecipient(s.UserId, s.Group)).ToList())
            .ToDictionary(s => s.UserId, s => s.Amount);

        _lines.AddRange(staff.Select(s =>
            new TipDistributionLine(Id, s, editedByHand: s.Amount != proposal.GetValueOrDefault(s.UserId))));
    }

    public bool HasManualEdits => _lines.Any(l => l.EditedByHand);

    // The old version stays in the database, and the day can be saved again.
    public void Reopen() => SoftDelete();

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);
}
