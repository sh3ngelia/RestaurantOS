using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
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
        ILogger<DemoDataSeeder> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _configuration = configuration;
        _logger = logger;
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
        var starters = new MenuCategory("Starters", "Cold and warm starters", 1, VatRate.Reduced, Course.Course1);
        var mains = new MenuCategory("Mains", "Main courses", 2, VatRate.Reduced, Course.Course2);
        var sides = new MenuCategory("Sides", null, 3, VatRate.Reduced, Course.Course2);
        var desserts = new MenuCategory("Desserts", null, 4, VatRate.Reduced, Course.Course3);
        var drinks = new MenuCategory("Drinks", "Wine and soft drinks", 5, VatRate.Standard, Course.Course1);
        _context.MenuCategories.AddRange(starters, mains, sides, desserts, drinks);

        // --- კერძები ---
        var frenchFries = new MenuItem("French Fries", null, 4.50m, sides.Id, fry.Id, 8);
        var truffleMash = new MenuItem("Truffle Mash", "Potato mash with black truffle", 7.00m, sides.Id, hot.Id, 10, Allergen.Milk);
        var grilledVegetables = new MenuItem("Grilled Vegetables", "Courgette, pepper and aubergine", 6.00m, sides.Id, grill.Id, 10);
        var gardenSalad = new MenuItem("Garden Salad", null, 5.50m, sides.Id, cold.Id, 5, Allergen.Mustard);
        var ribEye = new MenuItem("Rib Eye Steak", "300 g, dry-aged", 34.00m, mains.Id, grill.Id, 20);
        var sirloin = new MenuItem("Sirloin Steak", "250 g", 28.50m, mains.Id, grill.Id, 18);
        var fillet = new MenuItem("Beef Fillet", "200 g", 38.00m, mains.Id, grill.Id, 18);

        _context.MenuItems.AddRange(
            new MenuItem("Badrijani Nigvzit", "Fried aubergine rolls with walnut paste", 9.50m, starters.Id, cold.Id, 10, Allergen.Nuts),
            new MenuItem("Pkhali Trio", "Spinach, beetroot and leek pkhali", 8.50m, starters.Id, cold.Id, 10, Allergen.Nuts),
            new MenuItem("Caesar Salad", null, 11.00m, starters.Id, cold.Id, 10, Allergen.Gluten | Allergen.Eggs | Allergen.Milk | Allergen.Fish),

            new MenuItem("Khinkali (5 pcs)", "Pork and beef dumplings", 10.00m, mains.Id, hot.Id, 15, Allergen.Gluten),
            new MenuItem("Khachapuri Adjaruli", "Cheese bread with egg and butter", 16.00m, mains.Id, hot.Id, 20, Allergen.Gluten | Allergen.Eggs | Allergen.Milk),
            new MenuItem("Pork Mtsvadi", "Charcoal-grilled pork skewers", 18.50m, mains.Id, grill.Id, 25),
            new MenuItem("Chicken Tabaka", "Pressed fried chicken with garlic sauce", 17.00m, mains.Id, grill.Id, 30, Allergen.Milk),

            ribEye, sirloin, fillet,

            frenchFries, truffleMash, grilledVegetables, gardenSalad,
            new MenuItem("Fried Potatoes with Mushrooms", null, 6.50m, sides.Id, fry.Id, 12),

            new MenuItem("Pelamushi", "Grape pudding with walnuts", 7.00m, desserts.Id, pastry.Id, 5, Allergen.Nuts),
            new MenuItem("Honey Cake", null, 6.50m, desserts.Id, pastry.Id, 5, Allergen.Gluten | Allergen.Eggs | Allergen.Milk),

            new MenuItem("Saperavi (glass)", null, 8.00m, drinks.Id, bar.Id, 2, Allergen.Sulphites),
            new MenuItem("Mukuzani (glass)", null, 8.50m, drinks.Id, bar.Id, 2, Allergen.Sulphites),
            new MenuItem("Tarkhuna Lemonade", null, 4.00m, drinks.Id, bar.Id, 1),
            new MenuItem("Borjomi", null, 3.50m, drinks.Id, bar.Id, 1),
            new MenuItem("Espresso", null, 2.80m, drinks.Id, bar.Id, 2));

        var doneness = new OptionGroup("Doneness", 1, 1, 1,
        [
            new(null, "Rare", 0m),
            new(null, "Medium Rare", 0m),
            new(null, "Medium", 0m),
            new(null, "Well Done", 0m)
        ]);
        var sauce = new OptionGroup("Sauce", 0, 3, 2,
        [
            new(null, "Pepper Sauce", 2.50m, Allergen.Milk),
            new(null, "Herb Butter", 1.50m, Allergen.Milk),
            new(null, "Tkemali", 2.00m),
            new(null, "Walnut Sauce", 3.00m, Allergen.Nuts)
        ]);
        var side = new OptionGroup("Side", 1, 1, 3,
        [
            new(null, null, 0m, SideId: frenchFries.Id),
            new(null, null, 2.50m, SideId: truffleMash.Id),
            new(null, null, 1.50m, SideId: grilledVegetables.Id),
            new(null, null, 0m, SideId: gardenSalad.Id)
        ]);
        _context.OptionGroups.AddRange(doneness, sauce, side);
        foreach (var steak in new[] { ribEye, sirloin, fillet })
            steak.SetOptionGroups([doneness, sauce, side]);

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

    private void AddStaffIfMissing(string firstName, string lastName, string email, string passwordHash, UserRole role)
    {
        if (_context.Users.IgnoreQueryFilters().Any(u => u.Email == email))
            return;

        _context.Users.Add(new User(firstName, lastName, email, passwordHash, role));
    }
}

public record DemoStaffMember(string FirstName, string LastName, string Email, UserRole Role);