using Microsoft.Extensions.Configuration;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence;

public class DemoAccounts : IDemoAccounts
{
    private readonly HashSet<string> _seededEmails = new(StringComparer.OrdinalIgnoreCase);

    public DemoAccounts(IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("Demo:Enabled"))
            return;

        _seededEmails.UnionWith(DemoDataSeeder.Staff.Select(member => member.Email));

        if (configuration["Seed:ManagerEmail"] is { Length: > 0 } managerEmail)
            _seededEmails.Add(managerEmail);
    }

    public bool IsProtected(User user) => _seededEmails.Contains(user.Email);
}
