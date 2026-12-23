namespace RestaurantOS.Application.Reports;

public interface IReportService
{
    // Without a list of who worked, the people who took payments that day are counted as working.
    Task<DailyReportResponse> GetDailyAsync(
        DateOnly? date,
        IReadOnlyCollection<Guid>? worked,
        CancellationToken cancellationToken = default);

    // Only managers may save amounts that differ from the calculated proposal.
    Task<TipDistributionResponse> SaveTipDistributionAsync(
        DateOnly date,
        SaveTipDistributionRequest request,
        CancellationToken cancellationToken = default);

    Task ReopenTipDistributionAsync(DateOnly date, CancellationToken cancellationToken = default);

    Task<DaySummaryResponse> GetTodaySummaryAsync(CancellationToken cancellationToken = default);
}
