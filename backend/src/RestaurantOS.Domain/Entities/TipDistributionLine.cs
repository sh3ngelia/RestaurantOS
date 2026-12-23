using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class TipDistributionLine : BaseEntity
{
    public Guid TipDistributionId { get; private set; }
    public Guid UserId { get; private set; }
    // Kept as saved, so a name or role changed later can't change what was handed out.
    public string FullName { get; private set; } = string.Empty;
    public TipGroup Group { get; private set; }
    public decimal Amount { get; private set; }
    public bool EditedByHand { get; private set; }

    private TipDistributionLine() { }

    internal TipDistributionLine(Guid tipDistributionId, StaffTip tip, bool editedByHand)
    {
        TipDistributionId = tipDistributionId;
        UserId = tip.UserId;
        FullName = tip.FullName;
        Group = tip.Group;
        Amount = tip.Amount;
        EditedByHand = editedByHand;
    }
}

public record StaffTip(Guid UserId, string FullName, TipGroup Group, decimal Amount);
