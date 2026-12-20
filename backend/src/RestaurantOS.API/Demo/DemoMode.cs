using System.Threading.RateLimiting;
using RestaurantOS.Application.Authentication;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Enums;
using RestaurantOS.Infrastructure.Persistence;

namespace RestaurantOS.API.Demo;

public static class DemoMode
{
    private const string SignInRateLimit = "demo-sign-in";

    public static IServiceCollection AddDemoMode(this IServiceCollection services)
    {
        services.AddScoped<DemoDataReset>();
        services.AddHostedService<NightlyDemoReset>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(SignInRateLimit, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 20,
                        Window = TimeSpan.FromMinutes(1)
                    }));
        });

        return services;
    }

    public static IEndpointRouteBuilder MapDemoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/demo/{role}", SignInAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SignInRateLimit)
            .WithTags("Auth");

        return app;
    }

    private static async Task<IResult> SignInAsync(
        string role,
        IUserRepository userRepository,
        IJwtTokenGenerator tokenGenerator,
        IConfiguration configuration,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<UserRole>(role, ignoreCase: true, out var userRole) || !Enum.IsDefined(userRole))
            return Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found", detail: $"There is no demo account for '{role}'.");

        var email = userRole == UserRole.Manager
            ? configuration["Seed:ManagerEmail"]
            : DemoDataSeeder.Staff.FirstOrDefault(member => member.Role == userRole)?.Email;

        var user = string.IsNullOrWhiteSpace(email)
            ? null
            : await userRepository.GetByEmailAsync(email, cancellationToken);

        // A visitor signed in as manager can deactivate staff or change roles until the nightly reset.
        if (user is null || !user.IsActive || user.Role != userRole)
            return Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Conflict",
                detail: $"The demo {userRole} account is not available right now. The demo is reset every night.");

        return Results.Ok(new AuthResponse(tokenGenerator.GenerateToken(user), user.FullName, user.Role.ToString()));
    }
}
