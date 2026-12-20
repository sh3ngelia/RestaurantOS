using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Infrastructure.Persistence;

// მხოლოდ Development-ში: ცარიელ ბაზას რეალისტური demo მონაცემებით ავსებს
public class DemoDataSeeder
{
    private readonly RestaurantDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DemoDataSeeder> _logger;
    private readonly TimeProvider _timeProvider;

    // The demo sign-in logs in as these accounts, so it needs their emails too.
    public static readonly IReadOnlyList<DemoStaffMember> Staff =
    [
        new("Sara", "Hoffmann", "sara@restaurantos.local", UserRole.Host),
        new("Lukas", "Weber", "lukas@restaurantos.local", UserRole.Waiter),
        new("Jonas", "Wagner", "jonas@restaurantos.local", UserRole.Waiter),
        new("Mia", "Schulz", "mia@restaurantos.local", UserRole.Kitchen),
        new("Tom", "Becker", "tom@restaurantos.local", UserRole.Bar),
        new("Clara", "Fischer", "clara@restaurantos.local", UserRole.Accountant)
    ];

    public DemoDataSeeder(
        RestaurantDbContext context,
        IPasswordHasher passwordHasher,
        IConfiguration configuration,
        ILogger<DemoDataSeeder> logger,
        TimeProvider timeProvider)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _logger = logger;
        _timeProvider = timeProvider;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        // სადგურები უკვე არის? — ესე იგი ბაზა უკვე შევსებულია
        if (await _context.Stations.IgnoreQueryFilters().AnyAsync(cancellationToken))
            return;

        // --- სადგურები ---
        var cold = new Station("Cold", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 1);
        var hot = new Station("Hot", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 2);
        var grill = new Station("Grill", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 3);
        var fry = new Station("Fry", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 4);
        var pastry = new Station("Pastry", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 5);
        var bar = new Station("Bar", PreparationStation.Bar, firesImmediately: true, displayOrder: 6);
        _context.Stations.AddRange(cold, hot, grill, fry, pastry, bar);

        // --- კატეგორიები ---
        var starters = new MenuCategory("Starters", "Cold and warm starters", 1, VatRate.Reduced);
        var mains = new MenuCategory("Mains", "Main courses", 2, VatRate.Reduced);
        var sides = new MenuCategory("Sides", null, 3, VatRate.Reduced);
        var desserts = new MenuCategory("Desserts", null, 4, VatRate.Reduced);
        var drinks = new MenuCategory("Drinks", "Wine and soft drinks", 5, VatRate.Standard);
        _context.MenuCategories.AddRange(starters, mains, sides, desserts, drinks);

        // --- კერძები ---
        _context.MenuItems.AddRange(
            new MenuItem("Badrijani Nigvzit", "Fried aubergine rolls with walnut paste", 9.50m, starters.Id, cold.Id, 10, Allergen.Nuts),
            new MenuItem("Pkhali Trio", "Spinach, beetroot and leek pkhali", 8.50m, starters.Id, cold.Id, 10, Allergen.Nuts),
            new MenuItem("Caesar Salad", null, 11.00m, starters.Id, cold.Id, 10, Allergen.Gluten | Allergen.Eggs | Allergen.Milk | Allergen.Fish),

            new MenuItem("Khinkali (5 pcs)", "Pork and beef dumplings", 10.00m, mains.Id, hot.Id, 15, Allergen.Gluten),
            new MenuItem("Khachapuri Adjaruli", "Cheese bread with egg and butter", 16.00m, mains.Id, hot.Id, 20, Allergen.Gluten | Allergen.Eggs | Allergen.Milk),
            new MenuItem("Pork Mtsvadi", "Charcoal-grilled pork skewers", 18.50m, mains.Id, grill.Id, 25),
            new MenuItem("Chicken Tabaka", "Pressed fried chicken with garlic sauce", 17.00m, mains.Id, grill.Id, 30, Allergen.Milk),

            new MenuItem("French Fries", null, 4.50m, sides.Id, fry.Id, 8),
            new MenuItem("Fried Potatoes with Mushrooms", null, 6.50m, sides.Id, fry.Id, 12),

            new MenuItem("Pelamushi", "Grape pudding with walnuts", 7.00m, desserts.Id, pastry.Id, 5, Allergen.Nuts),
            new MenuItem("Honey Cake", null, 6.50m, desserts.Id, pastry.Id, 5, Allergen.Gluten | Allergen.Eggs | Allergen.Milk),

            new MenuItem("Saperavi (glass)", null, 8.00m, drinks.Id, bar.Id, 2, Allergen.Sulphites),
            new MenuItem("Mukuzani (glass)", null, 8.50m, drinks.Id, bar.Id, 2, Allergen.Sulphites),
            new MenuItem("Tarkhuna Lemonade", null, 4.00m, drinks.Id, bar.Id, 1),
            new MenuItem("Borjomi", null, 3.50m, drinks.Id, bar.Id, 1),
            new MenuItem("Espresso", null, 2.80m, drinks.Id, bar.Id, 2));

        // --- მაგიდები ---
        int[] capacities = [2, 2, 4, 4, 4, 6, 6, 8];
        for (var i = 0; i < capacities.Length; i++)
            _context.Tables.Add(new Table(i + 1, capacities[i]));

        // --- თანამშრომლები (თუ პაროლი მითითებულია User Secrets-ში) ---
        var staffPassword = _configuration["Seed:StaffPassword"];
        if (!string.IsNullOrWhiteSpace(staffPassword))
        {
            var hash = _passwordHasher.Hash(staffPassword);
            foreach (var member in Staff)
                AddStaffIfMissing(member.FirstName, member.LastName, member.Email, hash, member.Role);
        }

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Demo data created.");
    }

    // A few settled checks for the current restaurant day, so the daily report is not empty after a demo reset.
    public async Task SeedTodaysChecksAsync(CancellationToken cancellationToken = default)
    {
        var waiters = await _context.Users
            .Where(u => u.Role == UserRole.Waiter && u.IsActive)
            .OrderBy(u => u.FirstName)
            .ToListAsync(cancellationToken);

        if (waiters.Count == 0)
            return;

        var menu = await _context.MenuItems
            .Include(i => i.Category)
            .Include(i => i.Station)
            .ToDictionaryAsync(i => i.Name, cancellationToken);
        var tables = await _context.Tables.ToDictionaryAsync(t => t.TableNumber, cancellationToken);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var today = RestaurantClock.Today(_timeProvider);
        var first = waiters[0];
        var second = waiters.Count > 1 ? waiters[1] : first;
        var orders = new List<Order>();

        Order ServedCheck(int tableNumber, User waiter, params (string Name, int Quantity)[] items)
        {
            var order = new Order($"{today:yyMMdd}-{orders.Count + 1:D3}", OrderType.DineIn, tables[tableNumber].Id, waiter.Id);

            foreach (var (name, quantity) in items)
                order.AddItem(menu[name], quantity, Course.Main);

            order.SendRound([], now);

            foreach (var item in order.Items)
            {
                order.MarkItemReady(item.Id, now);
                order.MarkItemServed(item.Id);
            }

            orders.Add(order);
            return order;
        }

        var dinner = ServedCheck(1, first, ("Khinkali (5 pcs)", 2), ("Saperavi (glass)", 2));
        dinner.AddPayment(dinner.Balance, PaymentMethod.Card, 4.00m, first.Id, now);

        var family = ServedCheck(3, second, ("Khachapuri Adjaruli", 1), ("Pork Mtsvadi", 1), ("Tarkhuna Lemonade", 2), ("Borjomi", 1));
        family.AddPayment(family.Balance, PaymentMethod.Cash, 3.00m, second.Id, now, amountTendered: 50m);

        var split = ServedCheck(4, first, ("Caesar Salad", 1), ("Chicken Tabaka", 1), ("Mukuzani (glass)", 1), ("Espresso", 2));
        var half = split.Balance / 2;
        split.AddPayment(half, PaymentMethod.Card, 2.00m, first.Id, now);
        split.AddPayment(half, PaymentMethod.Cash, 1.95m, first.Id, now, amountTendered: 25m);

        var coffee = ServedCheck(6, second, ("Pkhali Trio", 1), ("Honey Cake", 1), ("Espresso", 1));
        coffee.AddPayment(coffee.Balance, PaymentMethod.Cash, 2.20m, second.Id, now, amountTendered: 20m);

        foreach (var order in orders)
            order.Close();

        _context.Orders.AddRange(orders);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Demo checks for today created.");
    }

    private void AddStaffIfMissing(string firstName, string lastName, string email, string passwordHash, UserRole role)
    {
        if (_context.Users.IgnoreQueryFilters().Any(u => u.Email == email))
            return;

        _context.Users.Add(new User(firstName, lastName, email, passwordHash, role));
    }
}

public record DemoStaffMember(string FirstName, string LastName, string Email, UserRole Role);