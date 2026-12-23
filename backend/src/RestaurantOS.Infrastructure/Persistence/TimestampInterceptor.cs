using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RestaurantOS.Domain.Common;

namespace RestaurantOS.Infrastructure.Persistence;

public class TimestampInterceptor : SaveChangesInterceptor
{
    private readonly TimeProvider _timeProvider;

    public TimestampInterceptor(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        StampTimes(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        StampTimes(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void StampTimes(DbContext? context)
    {
        if (context is null)
            return;

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        // Unchanged entries count too: an order whose only change is a new item is still updated.
        foreach (var entry in context.ChangeTracker.Entries<BaseEntity>())
        {
            // The demo history is added with times of its own.
            if (entry.State == EntityState.Added && entry.Entity.CreatedAt != default)
                continue;

            entry.Entity.StampTimes(now);
        }
    }
}
