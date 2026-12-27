using Microsoft.EntityFrameworkCore;
using RestaurantOS.Application.Common;
using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using RestaurantOS.Infrastructure.Persistence.Repositories;

namespace RestaurantOS.Infrastructure.Persistence;

// Each day's random generator is seeded from its date, so a day looks the same after every reset.
public class DemoHistorySeeder
{
    public const int Days = 30;

    // Counted back from today. Yesterday and today are left open, so there is a day to try it on.
    private const int FirstDayWithSavedTips = 2;
    private const int LastDayWithSavedTips = 6;

    private static readonly string[] VoidReasons =
    [
        "Guests left before the food came",
        "Opened on the wrong table, entered again on the right one"
    ];

    private readonly RestaurantDbContext _context;
    private readonly TimeProvider _timeProvider;

    public DemoHistorySeeder(RestaurantDbContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<int> SeedAsync(CancellationToken cancellationToken = default)
    {
        var waiters = await _context.Users
            .Where(u => u.Role == UserRole.Waiter && u.IsActive)
            .OrderBy(u => u.Email)
            .ToListAsync(cancellationToken);
        var menuItems = await _context.MenuItems
            .Include(i => i.Category)
            .Include(i => i.Station)
            .WithOptionGroups()
            .OrderBy(i => i.Name)
            .ToListAsync(cancellationToken);
        var tables = await _context.Tables.OrderBy(t => t.TableNumber).ToListAsync(cancellationToken);
        var staff = await _context.Users.Where(u => u.IsActive).ToListAsync(cancellationToken);
        var tipPool = await _context.TipPools.SingleAsync(cancellationToken);

        if (waiters.Count == 0 || menuItems.Count == 0 || tables.Count == 0)
            return 0;

        var menu = new DemoMenu(menuItems);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var today = RestaurantClock.Today(_timeProvider);
        var created = 0;

        // Everything here is added, never changed, so scanning for changes on every save is wasted work.
        _context.ChangeTracker.AutoDetectChangesEnabled = false;

        for (var daysAgo = Days - 1; daysAgo >= 0; daysAgo--)
        {
            var orders = new DemoDay(today.AddDays(-daysAgo), menu, tables, waiters).Orders(now);

            foreach (var order in orders)
                Add(order);

            if (daysAgo is >= FirstDayWithSavedTips and <= LastDayWithSavedTips)
                SaveTips(today.AddDays(-daysAgo), orders, tipPool, staff, editedByManager: daysAgo % 2 == 0);

            await _context.SaveChangesAsync(cancellationToken);
            // Saved days are never touched again, so change detection should not keep scanning them.
            _context.ChangeTracker.Clear();
            created += orders.Count;
        }

        _context.ChangeTracker.AutoDetectChangesEnabled = true;
        return created;
    }

    private void Add(DemoOrder demo)
    {
        _context.Orders.Add(demo.Order);
        Stamp(demo.Order, demo.OpenedAt, demo.EndedAt);

        foreach (var item in demo.Order.Items)
            Stamp(item, item.SentAt ?? demo.OpenedAt, item.ServedAt ?? demo.EndedAt);

        foreach (var payment in demo.Order.Payments)
            Stamp(payment, payment.PaidAt, null);
    }

    private void SaveTips(DateTime day, List<DemoOrder> orders, TipPool pool, List<User> staff, bool editedByManager)
    {
        var total = orders.Sum(o => o.Order.TipAmount);
        var savedBy = staff.FirstOrDefault(u => u.Role == (editedByManager ? UserRole.Manager : UserRole.Accountant));
        if (total == 0 || savedBy is null)
            return;

        // The order of the report's own proposal, so only the amounts moved below count as edited.
        var members = staff
            .Where(u => TipPool.GroupOf(u.Role) is not null)
            .OrderBy(u => TipPool.GroupOf(u.Role))
            .ThenBy(u => u.FullName)
            .ToDictionary(u => u.Id);
        var tips = pool
            .Split(total, members.Values.Select(u => new TipRecipient(u.Id, TipPool.GroupOf(u.Role)!.Value)).ToList())
            .Select(s => new StaffTip(s.UserId, members[s.UserId].FullName, s.Group, s.Amount))
            .ToList();

        if (editedByManager && tips.Count > 1 && tips[0].Amount >= 5m)
        {
            tips[0] = tips[0] with { Amount = tips[0].Amount - 5m };
            tips[^1] = tips[^1] with { Amount = tips[^1].Amount + 5m };
        }

        var savedAt = RestaurantClock.ToUtc(day.AddDays(1).AddHours(10));
        var distribution = new TipDistribution(DateOnly.FromDateTime(day), total, pool, tips, savedBy.Id, savedBy.FullName, savedAt);

        _context.TipDistributions.Add(distribution);
        Stamp(distribution, savedAt, null);
        foreach (var line in distribution.Lines)
            Stamp(line, savedAt, null);
    }

    // Order numbers and the report read these. TimestampInterceptor leaves entities alone that bring their own times.
    private void Stamp(BaseEntity entity, DateTime createdAt, DateTime? updatedAt)
    {
        var entry = _context.Entry((object)entity);
        entry.Property(nameof(BaseEntity.CreatedAt)).CurrentValue = createdAt;
        entry.Property(nameof(BaseEntity.UpdatedAt)).CurrentValue = updatedAt;
    }

    private sealed record DemoOrder(Order Order, DateTime OpenedAt, DateTime EndedAt);

    private sealed record Visit(DateTime OpenedAt, DateTime EndedAt, bool Lunch, int Guests, Table Table, User Waiter, int Seed);

    private sealed class DemoMenu
    {
        public DemoMenu(IReadOnlyList<MenuItem> items)
        {
            MenuItem[] In(string category) => items.Where(i => i.Category.Name == category).ToArray();

            Starters = In("Starters");
            Mains = In("Mains");
            Sides = In("Sides");
            Desserts = In("Desserts");
            var drinks = In("Drinks");
            Coffee = drinks.Where(i => i.Name.Contains("Espresso")).ToArray();
            Wine = drinks.Where(i => i.Allergens.HasFlag(Allergen.Sulphites)).ToArray();
            SoftDrinks = drinks.Except(Coffee).Except(Wine).ToArray();
            PreparationMinutes = items.ToDictionary(i => i.Id, i => i.PreparationTimeInMinutes);
        }

        public MenuItem[] Starters { get; }
        public MenuItem[] Mains { get; }
        public MenuItem[] Sides { get; }
        public MenuItem[] Desserts { get; }
        public MenuItem[] Wine { get; }
        public MenuItem[] SoftDrinks { get; }
        public MenuItem[] Coffee { get; }
        public Dictionary<Guid, int> PreparationMinutes { get; }
    }

    private sealed class DemoDay
    {
        private static readonly (int Guests, int Weight)[] PartySizes = [(1, 8), (2, 40), (3, 14), (4, 24), (5, 6), (6, 8)];
        private static readonly decimal[] Banknotes = [5m, 10m, 20m, 50m, 100m];

        private readonly DateTime _day;
        private readonly DemoMenu _menu;
        private readonly IReadOnlyList<Table> _tables;
        private readonly IReadOnlyList<User> _waiters;
        private readonly Random _random;

        public DemoDay(DateTime day, DemoMenu menu, IReadOnlyList<Table> tables, IReadOnlyList<User> waiters)
        {
            _day = day.Date;
            _menu = menu;
            _tables = tables;
            _waiters = waiters;
            _random = new Random(_day.Year * 10_000 + _day.Month * 100 + _day.Day);
        }

        // Today only gets the orders that were already over by now.
        public List<DemoOrder> Orders(DateTime now) =>
            PlanVisits()
                .Where(visit => visit.EndedAt <= now)
                .Select((visit, index) => Build(visit, $"{_day:yyMMdd}-{index + 1:D3}"))
                .ToList();

        private List<Visit> PlanVisits()
        {
            // Ruhetag.
            if (_day.DayOfWeek == DayOfWeek.Monday)
                return [];

            var (fewest, most) = _day.DayOfWeek switch
            {
                DayOfWeek.Friday or DayOfWeek.Saturday => (36, 45),
                DayOfWeek.Thursday or DayOfWeek.Sunday => (26, 34),
                _ => (20, 27)
            };
            var count = _random.Next(fewest, most + 1);
            var lunchCount = (int)Math.Round(count * (_day.DayOfWeek == DayOfWeek.Sunday ? 0.45 : 0.3));

            var starts = Enumerable.Range(0, count)
                .Select(i => i < lunchCount
                    ? (Lunch: true, Minute: Peaked(12 * 60, 14 * 60))
                    : (Lunch: false, Minute: Peaked(18 * 60, 21 * 60 + 45)))
                .OrderBy(start => start.Minute)
                .ToList();

            var lunchWaiter = _waiters[_day.DayOfYear % _waiters.Count];
            var tableFreeAt = _tables.ToDictionary(t => t.Id, _ => DateTime.MinValue);
            var visits = new List<Visit>();
            var dinnerIndex = 0;

            foreach (var (lunch, minute) in starts)
            {
                var openedAt = RestaurantClock.ToUtc(_day.AddMinutes(minute));
                var serviceEnds = RestaurantClock.ToUtc(_day.AddHours(lunch ? 15 : 23));
                var duration = lunch ? _random.Next(40, 76) : _random.Next(75, 131);
                var endedAt = Min(openedAt.AddMinutes(duration), serviceEnds);
                var guests = PartySize();
                var table = PickTable(guests, openedAt, tableFreeAt);
                tableFreeAt[table.Id] = endedAt;
                var waiter = lunch ? lunchWaiter : _waiters[dinnerIndex++ % _waiters.Count];

                visits.Add(new Visit(openedAt, endedAt, lunch, guests, table, waiter, _random.Next()));
            }

            return visits;
        }

        private DemoOrder Build(Visit visit, string orderNumber)
        {
            var random = new Random(visit.Seed);
            var order = new Order(orderNumber, OrderType.DineIn, visit.Table.Id, visit.Waiter.Id);
            AddMeal(order, random, visit);

            // Most tables look at the dessert menu only after the mains, which makes a second round.
            var dessertsLater = random.NextDouble() < 0.6;
            if (!dessertsLater)
                AddDesserts(order, random, visit);

            var sentAt = visit.OpenedAt.AddMinutes(random.Next(4, 11));
            // Split bills take a minute per payment, so the last one still lands before the guests leave.
            var payAt = visit.EndedAt.AddMinutes(-random.Next(8, 13));
            order.SendRound([], sentAt);
            var staffNames = new Dictionary<Guid, string> { [visit.Waiter.Id] = visit.Waiter.FullName };

            if (random.NextDouble() < 0.025)
            {
                var voidedAt = sentAt.AddMinutes(random.Next(5, 20));
                order.Void(VoidReasons[random.Next(VoidReasons.Length)], visit.Table.TableNumber, staffNames);
                return new DemoOrder(order, visit.OpenedAt, voidedAt);
            }

            if (random.NextDouble() < 0.06)
            {
                var waiting = order.Dishes().Where(i => i.Status is OrderItemStatus.Pending or OrderItemStatus.Held).ToList();
                if (waiting.Count > 1)
                    order.CancelItem(waiting[random.Next(waiting.Count)].Id);
            }

            var courses = order.Items.Where(i => i.Status == OrderItemStatus.Held).Select(i => i.Course).Distinct().Count();
            var step = (payAt - sentAt) / (courses + (dessertsLater ? 2 : 1));
            var firedAt = sentAt;

            while (true)
            {
                ServeFired(order, random, firedAt, firedAt + step);
                if (!order.Items.Any(i => i.Status == OrderItemStatus.Held))
                    break;

                firedAt += step;
                order.FireNextCourse(firedAt);
            }

            if (dessertsLater && AddDesserts(order, random, visit))
            {
                firedAt += step;
                order.SendRound([], firedAt);
                if (order.Items.Any(i => i.Status == OrderItemStatus.Held))
                    order.FireNextCourse(firedAt);
                ServeFired(order, random, firedAt, firedAt + step);
            }

            Pay(order, random, visit, payAt);
            order.Close(visit.Table.TableNumber, staffNames);
            return new DemoOrder(order, visit.OpenedAt, visit.EndedAt);
        }

        private void AddMeal(Order order, Random random, Visit visit)
        {
            for (var seat = 1; seat <= visit.Guests; seat++)
            {
                Add(order, random, _menu.Mains, seat);

                var drinks = visit.Lunch ? 1 : random.Next(1, 3);
                for (var i = 0; i < drinks; i++)
                    Add(order, random, random.NextDouble() < (visit.Lunch ? 0.15 : 0.5) ? _menu.Wine : _menu.SoftDrinks, seat);
            }

            // Starters and sides are shared by the table, so no seat pays for them alone.
            var starters = visit.Lunch ? (random.NextDouble() < 0.2 ? 1 : 0) : random.NextDouble() < 0.6 ? (visit.Guests + 1) / 2 : 0;
            for (var i = 0; i < starters; i++)
                Add(order, random, _menu.Starters, null);

            if (random.NextDouble() < (visit.Lunch ? 0.2 : 0.35))
                Add(order, random, _menu.Sides, null);
        }

        private bool AddDesserts(Order order, Random random, Visit visit)
        {
            var before = order.Items.Count;

            for (var seat = 1; seat <= visit.Guests; seat++)
            {
                if (!visit.Lunch && random.NextDouble() < 0.3)
                    Add(order, random, _menu.Desserts, seat);

                if (random.NextDouble() < (visit.Lunch ? 0.35 : 0.25))
                    Add(order, random, _menu.Coffee, seat, Course.Course3);
            }

            return order.Items.Count > before;
        }

        private static void Add(Order order, Random random, MenuItem[] choices, int? seat, Course? course = null)
        {
            if (choices.Length == 0)
                return;

            var choice = choices[random.Next(choices.Length)];
            var options = choice.OptionGroups.SelectMany(g => PickOptions(g, random)).ToList();
            order.AddItem(choice, 1, course ?? choice.Category.DefaultCourse, seatNumber: seat, optionIds: options);
        }

        // Half the tables want a sauce, hardly anyone wants two.
        private static IEnumerable<Guid> PickOptions(OptionGroup group, Random random)
        {
            var count = group.MinChoices;
            while (count < Math.Min(group.MaxChoices, group.Options.Count) && random.NextDouble() < (count == 0 ? 0.5 : 0.1))
                count++;

            return group.Options.OrderBy(_ => random.Next()).Take(count).Select(o => o.Id).ToList();
        }

        private void ServeFired(Order order, Random random, DateTime firedAt, DateTime servedBy)
        {
            var window = Math.Max(1, (int)(servedBy - firedAt).TotalMinutes - 1);

            foreach (var item in order.Items.Where(i => i.Status == OrderItemStatus.Pending).ToList())
            {
                var minutes = Math.Clamp(_menu.PreparationMinutes[item.MenuItemId] + random.Next(-2, 5), 1, window);
                order.MarkItemReady(item.Id, firedAt.AddMinutes(minutes));
            }

            foreach (var dish in order.Dishes().Where(i => i.Status == OrderItemStatus.Ready).ToList())
            {
                var readyAt = order.SidesOf(dish).Append(dish).Max(i => i.ReadyAt!.Value);
                order.MarkItemServed(dish.Id, readyAt.AddMinutes(1));
            }
        }

        private static void Pay(Order order, Random random, Visit visit, DateTime payAt)
        {
            var waiterId = visit.Waiter.Id;

            if (visit.Guests == 1 || random.NextDouble() >= 0.25)
            {
                TakePayment(order, random, waiterId, payAt, order.Balance, null);
                return;
            }

            if (random.NextDouble() < 0.5)
            {
                var parts = Math.Min(visit.Guests, random.Next(2, 5));
                var part = Math.Floor(order.Balance / parts * 100) / 100;
                for (var i = 1; i <= parts; i++)
                    TakePayment(order, random, waiterId, payAt.AddMinutes(i - 1), i == parts ? order.Balance : part, null);
                return;
            }

            var seats = order.Items
                .Where(i => i.SeatNumber.HasValue && i.Status == OrderItemStatus.Served)
                .GroupBy(i => i.SeatNumber)
                .OrderBy(seat => seat.Key)
                .ToList();
            var minute = 0;

            foreach (var seat in seats)
                TakePayment(order, random, waiterId, payAt.AddMinutes(minute++), null, seat.Select(i => i.Id).ToList());

            if (order.Balance > 0)
                TakePayment(order, random, waiterId, payAt.AddMinutes(minute), order.Balance, null);
        }

        private static void TakePayment(Order order, Random random, Guid waiterId, DateTime paidAt, decimal? amount, List<Guid>? itemIds)
        {
            var due = amount ?? order.Items.Where(i => itemIds!.Contains(i.Id)).Sum(i => i.TotalPrice);
            var card = random.NextDouble() < 0.7;
            var tip = random.NextDouble() < 0.8 ? Tip(due, random, card) : 0m;
            decimal? tendered = card ? null : Tendered(due + tip, random);
            var method = card ? PaymentMethod.Card : PaymentMethod.Cash;

            if (itemIds is null)
                order.AddPayment(due, method, tip, waiterId, paidAt, tendered);
            else
                order.AddPayment(itemIds, method, tip, waiterId, paidAt, tendered);
        }

        // Guests add 5 to 10 percent and round up: to the next 50 cents on a card, to the next euro in cash.
        private static decimal Tip(decimal due, Random random, bool card)
        {
            var step = card ? 0.5m : 1m;
            var withTip = due * (1.05m + (decimal)random.NextDouble() * 0.05m);
            var tip = Math.Ceiling(withTip / step) * step - due;

            // On a small amount the round-up alone can pass 10 percent.
            return tip <= due * 0.1m ? tip : Math.Round(withTip - due, 2);
        }

        private static decimal Tendered(decimal total, Random random)
        {
            if (random.NextDouble() < 0.3)
                return total;

            foreach (var note in Banknotes)
                if (note >= total)
                    return note;

            return Math.Ceiling(total / 10) * 10;
        }

        private int PartySize()
        {
            var roll = _random.Next(PartySizes.Sum(size => size.Weight));
            foreach (var (guests, weight) in PartySizes)
            {
                if (roll < weight)
                    return guests;
                roll -= weight;
            }

            return 2;
        }

        // The smallest free table that seats the party; a busy evening may double up on one.
        private Table PickTable(int guests, DateTime openedAt, Dictionary<Guid, DateTime> tableFreeAt)
        {
            var fitting = _tables.Where(t => t.Capacity >= guests).OrderBy(t => t.Capacity).ToList();
            if (fitting.Count == 0)
                return _tables.MaxBy(t => t.Capacity)!;

            return fitting.FirstOrDefault(t => tableFreeAt[t.Id] <= openedAt) ?? fitting[_random.Next(fitting.Count)];
        }

        // Two dice instead of one: arrivals bunch in the middle of the service.
        private int Peaked(int from, int to) => from + (int)((to - from) * (_random.NextDouble() + _random.NextDouble()) / 2);

        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    }
}
