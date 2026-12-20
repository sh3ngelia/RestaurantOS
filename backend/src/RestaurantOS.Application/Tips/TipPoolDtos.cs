namespace RestaurantOS.Application.Tips;

public record TipPoolResponse(int ServicePercent, int KitchenPercent, int BarPercent);

public record UpdateTipPoolRequest(int ServicePercent, int KitchenPercent, int BarPercent);
