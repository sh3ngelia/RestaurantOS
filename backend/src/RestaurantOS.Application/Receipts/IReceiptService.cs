namespace RestaurantOS.Application.Receipts;

public interface IReceiptService
{
    Task<ReceiptResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default);
}
