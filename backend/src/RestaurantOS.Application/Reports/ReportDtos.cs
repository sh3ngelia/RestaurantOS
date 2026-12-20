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
    OrderLosses Voided);

public record ReportVatLine(VatRate Rate, string Letter, decimal Percent, decimal Net, decimal Vat, decimal Gross);

public record PaymentMethodTotal(PaymentMethod Method, int Count, decimal Amount, decimal Tips);

// What each person took in: the cash they hand over includes the cash tips.
public record StaffTakings(Guid UserId, string FullName, UserRole Role, int Payments, decimal Cash, decimal Card, decimal Tips);

public record TipDistributionResponse(
    decimal Total,
    decimal Undistributed,
    IReadOnlyList<TipGroupTotal> Groups,
    IReadOnlyList<TipPoolMember> Staff);

public record TipGroupTotal(TipGroup Group, int SharePercent, decimal Amount);

public record TipPoolMember(Guid UserId, string FullName, UserRole Role, TipGroup Group, bool Worked, decimal Amount);

public record OrderLosses(int Count, decimal Value);

public record DaySummaryResponse(DateOnly Date, int ChecksSettled, decimal? NetSales, decimal? AverageCheck);
