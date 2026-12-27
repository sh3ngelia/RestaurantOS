using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Infrastructure.Authentication;
using RestaurantOS.Infrastructure.Persistence;
using RestaurantOS.Infrastructure.Persistence.Repositories;

namespace RestaurantOS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

        services.AddSingleton<TimestampInterceptor>();
        services.AddDbContext<RestaurantDbContext>((sp, options) =>
            options.UseNpgsql(connectionString).AddInterceptors(sp.GetRequiredService<TimestampInterceptor>()));

        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        
        services.AddSingleton<IJwtTokenGenerator, JwtTokenGenerator>();

        services.AddScoped<IUserRepository, UserRepository>();

        services.AddScoped<IStationRepository, StationRepository>();

        services.AddScoped<DatabaseSeeder>();

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<RestaurantDbContext>());

        services.AddScoped<IMenuCategoryRepository, MenuCategoryRepository>();
        services.AddScoped<IMenuItemRepository, MenuItemRepository>();
        services.AddScoped<IOptionGroupRepository, OptionGroupRepository>();

        services.AddScoped<ITableRepository, TableRepository>();

        services.AddScoped<IReservationRepository, ReservationRepository>();

        services.AddScoped<IOrderRepository, OrderRepository>();

        services.AddScoped<ITipPoolRepository, TipPoolRepository>();
        services.AddScoped<ITipDistributionRepository, TipDistributionRepository>();

        services.AddSingleton(configuration.GetSection(RestaurantInfo.SectionName).Get<RestaurantInfo>() ?? new RestaurantInfo());

        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<DemoHistorySeeder>();
        services.AddSingleton<IDemoAccounts, DemoAccounts>();

        return services;
    }

    public static async Task MigrateDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await services.GetRequiredService<RestaurantDbContext>().Database.MigrateAsync(cancellationToken);
    }
}