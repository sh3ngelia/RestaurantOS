using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using RestaurantOS.API.Demo;
using RestaurantOS.API.Middleware;
using RestaurantOS.API.OpenApi;
using RestaurantOS.API.Realtime;
using RestaurantOS.API.Services;
using RestaurantOS.Application;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Infrastructure;
using RestaurantOS.Infrastructure.Authentication;
using RestaurantOS.Infrastructure.Persistence;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Render sets PORT. Without it the usual URLs apply: launchSettings locally, 8080 in the container.
var port = builder.Configuration["PORT"];
var behindProxy = !string.IsNullOrWhiteSpace(port);
if (behindProxy)
    builder.WebHost.UseSetting(WebHostDefaults.HttpPortsKey, port);

var demoEnabled = builder.Configuration.GetValue<bool>("Demo:Enabled");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddInfrastructure(builder.Configuration);

var jwtSettings = builder.Configuration
    .GetSection(JwtSettings.SectionName)
    .Get<JwtSettings>()
    ?? throw new InvalidOperationException("JwtSettings are not configured.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken) &&
                    context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              // The SignalR client sends its negotiate request with credentials.
              .AllowCredentials());
});

// Render terminates HTTPS and forwards plain HTTP. Its proxy addresses are not known in advance.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddHealthChecks();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddSignalR();
builder.Services.AddScoped<IKitchenNotifier, SignalRKitchenNotifier>();

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

if (demoEnabled)
    builder.Services.AddDemoMode();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Testing") || demoEnabled)
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "RestaurantOS API");
    });

    using var scope = app.Services.CreateScope();

    if (demoEnabled)
    {
        await scope.ServiceProvider.MigrateDatabaseAsync();
        // The free server sleeps and restarts, so the 04:00 reset can be missed. Every start begins fresh.
        await scope.ServiceProvider.GetRequiredService<DemoDataReset>().ResetAsync();
    }
    else
    {
        var seeder = scope.ServiceProvider.GetRequiredService<DatabaseSeeder>();
        await seeder.SeedAsync();
        var demoSeeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
        await demoSeeder.SeedAsync();
    }
}

// Render redirects to HTTPS at its edge and calls the app over plain HTTP, which has no HTTPS port to redirect to.
if (!behindProxy)
    app.UseHttpsRedirection();

app.UseCors("Frontend");

if (demoEnabled)
    app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();
app.MapHub<KitchenHub>("/hubs/kitchen");

if (demoEnabled)
    app.MapDemoEndpoints();

app.Run();