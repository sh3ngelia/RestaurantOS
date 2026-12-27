using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Receipts;

public record ReceiptResponse(
    string RestaurantName,
    IReadOnlyList<string> RestaurantAddress,
    string OrderNumber,
    int? TableNumber,
    string? WaiterName,
    // Berlin wall-clock time, so it reads the same wherever the receipt is opened.
    DateTime IssuedAt,
    IReadOnlyList<ReceiptLine> Lines,
    decimal Total,
    IReadOnlyList<ReceiptVatLine> Vat,
    IReadOnlyList<ReceiptPayment> Payments,
    decimal PaidAmount,
    decimal Balance,
    decimal TipAmount,
    string Notice);

public record ReceiptLine(
    int Quantity,
    string Name,
    decimal UnitPrice,
    decimal Total,
    string VatLetter,
    IReadOnlyList<ReceiptOption> Options);

// Its price comes on top of the line above. Without a surcharge both amounts are 0 and only the name is printed.
public record ReceiptOption(string Name, decimal UnitPrice, decimal Total, string VatLetter);

public record ReceiptVatLine(string Letter, decimal Percent, decimal Net, decimal Vat, decimal Gross);

public record ReceiptPayment(
    PaymentMethod Method,
    decimal Amount,
    decimal Tip,
    decimal? AmountTendered,
    decimal? Change,
    string? ReceivedBy);
