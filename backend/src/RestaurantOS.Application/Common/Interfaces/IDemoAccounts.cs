using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Common.Interfaces;

public interface IDemoAccounts
{
    bool IsProtected(User user);
}
