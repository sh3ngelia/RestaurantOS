using FluentValidation;
using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Reports;

public class ReportService : IReportService
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUserRepository _userRepository;
    private readonly ITipPoolRepository _tipPoolRepository;
    private readonly ITipDistributionRepository _tipDistributionRepository;
    private readonly ITableRepository _tableRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IValidator<SaveTipDistributionRequest> _saveTipsValidator;
    private readonly TimeProvider _timeProvider;

    public ReportService(
        IOrderRepository orderRepository,
        IUserRepository userRepository,
        ITipPoolRepository tipPoolRepository,
        ITipDistributionRepository tipDistributionRepository,
        ITableRepository tableRepository,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IValidator<SaveTipDistributionRequest> saveTipsValidator,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _userRepository = userRepository;
        _tipPoolRepository = tipPoolRepository;
        _tipDistributionRepository = tipDistributionRepository;
        _tableRepository = tableRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _saveTipsValidator = saveTipsValidator;
        _timeProvider = timeProvider;
    }

    public async Task<DailyReportResponse> GetDailyAsync(
        DateOnly? date,
        IReadOnlyCollection<Guid>? worked,
        CancellationToken cancellationToken = default)
    {
        var day = date ?? DateOnly.FromDateTime(RestaurantClock.Today(_timeProvider));
        var (fromUtc, toUtc) = DayWindow(day);

        var settled = await _orderRepository.GetSettledAsync(fromUtc, toUtc, cancellationToken);
        var cancelled = await _orderRepository.GetCancelledAsync(fromUtc, toUtc, cancellationToken);
        var users = (await _userRepository.GetAllAsync(cancellationToken)).ToDictionary(u => u.Id);
        var pool = await _tipPoolRepository.GetAsync(cancellationToken);
        var savedTips = await _tipDistributionRepository.GetByDateAsync(day, cancellationToken);
        var tableNumbers = (await _tableRepository.GetAllAsync(cancellationToken)).ToDictionary(t => t.Id, t => t.TableNumber);

        var vat = SumVat(settled);
        var grossSales = settled.Sum(o => o.TotalAmount);
        var payments = settled.SelectMany(o => o.Payments).ToList();
        var tipTotal = payments.Sum(p => p.Tip);

        var paymentsByMethod = payments
            .GroupBy(p => p.Method)
            .OrderBy(g => g.Key)
            .Select(g => new PaymentMethodTotal(g.Key, g.Count(), g.Sum(p => p.Amount), g.Sum(p => p.Tip)))
            .ToList();

        var takings = payments
            .GroupBy(p => p.ReceivedByUserId)
            .Where(g => users.ContainsKey(g.Key))
            .Select(g => new StaffTakings(
                g.Key,
                users[g.Key].FullName,
                users[g.Key].Role,
                g.Count(),
                g.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount + p.Tip),
                g.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount + p.Tip),
                g.Sum(p => p.Tip)))
            .OrderBy(t => t.FullName)
            .ToList();

        var tookPayments = payments.Select(p => p.ReceivedByUserId).ToHashSet();
        var distribution = savedTips is not null
            ? ToResponse(savedTips, tipTotal)
            : DistributeTips(pool, tipTotal, users.Values, tookPayments, worked?.ToHashSet() ?? tookPayments);

        return new DailyReportResponse(
            day,
            settled.Count,
            grossSales,
            vat.Sum(l => l.Net),
            AverageCheck(grossSales, settled.Count),
            vat,
            paymentsByMethod,
            tipTotal,
            takings,
            distribution,
            Losses(cancelled.Where(o => o.VoidReason is null)),
            Losses(cancelled.Where(o => o.VoidReason is not null)),
            ListChecks(settled, cancelled, users, tableNumbers));
    }

    public async Task<TipDistributionResponse> SaveTipDistributionAsync(
        DateOnly date,
        SaveTipDistributionRequest request,
        CancellationToken cancellationToken = default)
    {
        await _saveTipsValidator.ValidateAndThrowAsync(request, cancellationToken);

        if (await _tipDistributionRepository.GetByDateAsync(date, cancellationToken) is not null)
            throw new ConflictException("The tips of this day are already saved. A manager can reopen the day.");

        var (fromUtc, toUtc) = DayWindow(date);
        var settled = await _orderRepository.GetSettledAsync(fromUtc, toUtc, cancellationToken);
        var users = (await _userRepository.GetAllAsync(cancellationToken)).ToDictionary(u => u.Id);
        var pool = await _tipPoolRepository.GetAsync(cancellationToken);

        var savedBy = _currentUser.UserId is { } userId && users.TryGetValue(userId, out var user)
            ? user
            : throw new AuthenticationFailedException("Unknown user.");

        // In the order of the proposal, because the first person in a group takes its leftover cents.
        var staff = request.Staff
            .Select(s => ToStaffTip(s, users))
            .OrderBy(s => s.Group)
            .ThenBy(s => s.FullName)
            .ThenBy(s => s.UserId)
            .ToList();

        var distribution = new TipDistribution(
            date,
            settled.Sum(o => o.TipAmount),
            pool,
            staff,
            savedBy.Id,
            savedBy.FullName,
            _timeProvider.GetUtcNow().UtcDateTime);

        if (distribution.HasManualEdits && !_currentUser.IsInRole(UserRole.Manager))
            throw new ForbiddenException("Only managers can change tip amounts by hand.");

        _tipDistributionRepository.Add(distribution);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToResponse(distribution, distribution.Total);
    }

    public async Task ReopenTipDistributionAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var distribution = await _tipDistributionRepository.GetByDateAsync(date, cancellationToken)
            ?? throw new ConflictException("The tips of this day are not saved, so there is nothing to reopen.");

        distribution.Reopen();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<DaySummaryResponse> GetTodaySummaryAsync(CancellationToken cancellationToken = default)
    {
        var day = DateOnly.FromDateTime(RestaurantClock.Today(_timeProvider));
        var (fromUtc, toUtc) = DayWindow(day);
        var settled = await _orderRepository.GetSettledAsync(fromUtc, toUtc, cancellationToken);

        // Waiters see their own checks and no sales figures.
        if (_currentUser.IsInRole(UserRole.Waiter))
            return new DaySummaryResponse(day, settled.Count(o => o.WaiterId == _currentUser.UserId), null, null);

        var grossSales = settled.Sum(o => o.TotalAmount);
        return new DaySummaryResponse(day, settled.Count, SumVat(settled).Sum(l => l.Net), AverageCheck(grossSales, settled.Count));
    }

    private static (DateTime FromUtc, DateTime ToUtc) DayWindow(DateOnly day)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        return (RestaurantClock.StartOfDayUtc(start), RestaurantClock.StartOfDayUtc(start.AddDays(1)));
    }

    // Summed from each order's own breakdown, so the day matches its receipts to the cent.
    private static List<ReportVatLine> SumVat(IEnumerable<Order> orders) =>
        orders
            .SelectMany(o => o.VatBreakdown())
            .GroupBy(l => (l.Rate, l.Percent))
            .OrderBy(g => g.Key.Rate)
            .Select(g => new ReportVatLine(
                g.Key.Rate,
                g.Key.Rate.Letter(),
                g.Key.Percent,
                g.Sum(l => l.Net),
                g.Sum(l => l.VatAmount),
                g.Sum(l => l.Gross)))
            .ToList();

    private static decimal AverageCheck(decimal grossSales, int checks) =>
        checks == 0 ? 0 : Math.Round(grossSales / checks, 2, MidpointRounding.AwayFromZero);

    private static List<ReportCheck> ListChecks(
        IEnumerable<Order> settled,
        IEnumerable<Order> cancelled,
        Dictionary<Guid, User> users,
        Dictionary<Guid, int> tableNumbers)
    {
        // A closed order shows the table and waiter saved when it closed, as its receipt does.
        ReportCheck Check(Order order, DateTime closedAtUtc, decimal total, CheckStatus status) => new(
            order.Id,
            order.OrderNumber,
            RestaurantClock.ToLocal(closedAtUtc),
            order.ClosedTableNumber ?? (order.TableId is { } tableId && tableNumbers.TryGetValue(tableId, out var number) ? number : null),
            order.ClosedWaiterName ?? (order.WaiterId is { } waiterId ? users.GetValueOrDefault(waiterId)?.FullName : null),
            total,
            order.Payments.Count switch
            {
                0 => null,
                1 => order.Payments.Single().Method == PaymentMethod.Cash ? CheckPayment.Cash : CheckPayment.Card,
                _ => CheckPayment.Split
            },
            order.Payments.Sum(p => p.Tip),
            status);

        // The same times that put each order on this day in the repository queries.
        return settled
            .Select(o => Check(o, o.Payments.Max(p => (DateTime?)p.PaidAt) ?? o.UpdatedAt ?? o.CreatedAt, o.TotalAmount, CheckStatus.Closed))
            .Concat(cancelled.Select(o => Check(
                o,
                o.UpdatedAt ?? o.CreatedAt,
                o.Items.Sum(i => i.TotalPrice),
                o.VoidReason is null ? CheckStatus.Cancelled : CheckStatus.Voided)))
            .OrderByDescending(c => c.ClosedAt)
            .ThenByDescending(c => c.OrderNumber, StringComparer.Ordinal)
            .ToList();
    }

    private static OrderLosses Losses(IEnumerable<Order> orders)
    {
        var list = orders.ToList();
        return new OrderLosses(list.Count, list.SelectMany(o => o.Items).Sum(i => i.TotalPrice));
    }

    private static TipDistributionResponse DistributeTips(
        TipPool pool,
        decimal tipTotal,
        IEnumerable<User> users,
        IReadOnlySet<Guid> tookPayments,
        IReadOnlySet<Guid> worked)
    {
        var members = users
            .Select(u => (User: u, Group: TipPool.GroupOf(u.Role)))
            .Where(m => m.Group is not null && (m.User.IsActive || tookPayments.Contains(m.User.Id)))
            .OrderBy(m => m.Group)
            .ThenBy(m => m.User.FullName)
            .ThenBy(m => m.User.Id)
            .ToList();

        var shares = pool
            .Split(tipTotal, members
                .Where(m => worked.Contains(m.User.Id))
                .Select(m => new TipRecipient(m.User.Id, m.Group!.Value))
                .ToList())
            .ToDictionary(s => s.UserId, s => s.Amount);

        var groups = Enum.GetValues<TipGroup>()
            .Select(g => new TipGroupTotal(g, pool.ShareOf(g), members.Where(m => m.Group == g).Sum(m => shares.GetValueOrDefault(m.User.Id))))
            .ToList();

        var staff = members
            .Select(m => new TipPoolMember(
                m.User.Id,
                m.User.FullName,
                m.Group!.Value,
                worked.Contains(m.User.Id),
                shares.GetValueOrDefault(m.User.Id),
                EditedByHand: false))
            .ToList();

        return new TipDistributionResponse(tipTotal, tipTotal - shares.Values.Sum(), groups, staff, Saved: null);
    }

    private static StaffTip ToStaffTip(TipAmountRequest request, Dictionary<Guid, User> users) =>
        users.GetValueOrDefault(request.UserId) is { } user && TipPool.GroupOf(user.Role) is { } group
            ? new StaffTip(user.Id, user.FullName, group, request.Amount)
            : throw new NotFoundException("Tip pool member", request.UserId);

    private static TipDistributionResponse ToResponse(TipDistribution saved, decimal tipTotal) =>
        new(
            tipTotal,
            tipTotal - saved.Total,
            Enum.GetValues<TipGroup>()
                .Select(g => new TipGroupTotal(g, null, saved.Lines.Where(l => l.Group == g).Sum(l => l.Amount)))
                .ToList(),
            saved.Lines
                .OrderBy(l => l.Group)
                .ThenBy(l => l.FullName)
                .Select(l => new TipPoolMember(l.UserId, l.FullName, l.Group, Worked: true, l.Amount, l.EditedByHand))
                .ToList(),
            new TipDistributionSave(saved.SavedByName, RestaurantClock.ToLocal(saved.SavedAt)));
}
