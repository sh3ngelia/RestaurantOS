using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOS.Application.Authentication;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Receipts;
using RestaurantOS.Application.Reports;
using RestaurantOS.Application.Reservations;
using RestaurantOS.Application.Staff;
using RestaurantOS.Application.Stations;
using RestaurantOS.Application.Tables;
using RestaurantOS.Application.Tips;

namespace RestaurantOS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();

        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);

        services.AddScoped<IMenuCategoryService, MenuCategoryService>();

        services.AddScoped<IMenuItemService, MenuItemService>();

        services.AddScoped<IOptionGroupService, OptionGroupService>();

        services.AddScoped<ITableService, TableService>();

        services.AddScoped<IReservationService, ReservationService>();

        services.AddScoped<IOrderService, OrderService>();

        services.AddScoped<IStaffService, StaffService>();

        services.AddScoped<IStationService, StationService>();

        services.AddScoped<IKitchenService, KitchenService>();

        services.AddScoped<IReceiptService, ReceiptService>();

        services.AddScoped<IReportService, ReportService>();

        services.AddScoped<ITipPoolService, TipPoolService>();

        return services;
    }
}