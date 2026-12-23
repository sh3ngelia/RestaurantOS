using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Reports;

public record DailyReportResponse(
    DateOnly Date,
    int ClosedOrders,
    decimal GrossSales,
    decimal NetSales,
    decimal AverageCheck,
    IReadOnlyList<ReportVatLine> Vat,
    IReadOnlyList<PaymentMethodTotal> PaymentsByMethod,
    decimal TipTotal,
    IReadOnlyList<StaffTakings> TakingsByStaff,
    TipDistributionResponse TipDistribution,
    OrderLosses Cancelled,
    OrderLosses Voided,
    IReadOnlyList<ReportCheck> Checks);

public record ReportVatLine(VatRate Rate, string Letter, decimal Percent, decimal Net, decimal Vat, decimal Gross);

public record PaymentMethodTotal(PaymentMethod Method, int Count, decimal Amount, decimal Tips);

// What each person took in: the cash they hand over includes the cash tips.
public record StaffTakings(Guid UserId, string FullName, UserRole Role, int Payments, decimal Cash, decimal Card, decimal Tips);

// Saved is null while this is only the calculated proposal. Undistributed on a saved day means tips came in later.
public record TipDistributionResponse(
    decimal Total,
    decimal Undistributed,
    IReadOnlyList<TipGroupTotal> Groups,
    IReadOnlyList<TipPoolMember> Staff,
    TipDistributionSave? Saved);

// SavedAt is restaurant time.
public record TipDistributionSave(string SavedBy, DateTime SavedAt);

// No percentage on a saved day: amounts may be edited by hand, and the shares can change afterwards.
public record TipGroupTotal(TipGroup Group, int? SharePercent, decimal Amount);

public record TipPoolMember(Guid UserId, string FullName, TipGroup Group, bool Worked, decimal Amount, bool EditedByHand);

// Everyone who worked, with the amount shown on the page.
public record SaveTipDistributionRequest(IReadOnlyList<TipAmountRequest> Staff);

public record TipAmountRequest(Guid UserId, decimal Amount);

public record OrderLosses(int Count, decimal Value);

public enum CheckStatus
{
    Closed,
    Cancelled,
    Voided
}

public enum CheckPayment
{
    Cash,
    Card,
    Split
}

// ClosedAt is restaurant time. A cancelled or voided check shows the value of its items, as the losses do.
public record ReportCheck(
    Guid OrderId,
    string OrderNumber,
    DateTime ClosedAt,
    int? TableNumber,
    string? WaiterName,
    decimal Total,
    CheckPayment? PaidBy,
    decimal Tip,
    CheckStatus Status);

public record DaySummaryResponse(DateOnly Date, int ChecksSettled, decimal? NetSales, decimal? AverageCheck);
