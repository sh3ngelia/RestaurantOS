using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Receipts;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.API.Controllers;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController : ControllerBase
{
    private const string FloorRoles = $"{nameof(UserRole.Waiter)},{nameof(UserRole.Manager)}";
    private const string ProductionRoles = $"{nameof(UserRole.Kitchen)},{nameof(UserRole.Bar)},{nameof(UserRole.Manager)}";
    private const string FireRoles = $"{nameof(UserRole.Waiter)},{nameof(UserRole.Kitchen)},{nameof(UserRole.Manager)}";
    private const string ReceiptRoles = $"{nameof(UserRole.Waiter)},{nameof(UserRole.Manager)},{nameof(UserRole.Accountant)}";
    private readonly IOrderService _orderService;
    private readonly IReceiptService _receiptService;

    public OrdersController(IOrderService orderService, IReceiptService receiptService)
    {
        _orderService = orderService;
        _receiptService = receiptService;
    }

    [HttpGet]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<IReadOnlyList<OrderResponse>>> GetOpen([FromQuery] Guid? tableId, CancellationToken ct) =>
        Ok(await _orderService.GetOpenAsync(tableId, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderResponse>> GetById(Guid id, CancellationToken ct) =>
        Ok(await _orderService.GetByIdAsync(id, ct));

    [HttpPost]
    [ProducesResponseType<OrderResponse>(StatusCodes.Status201Created)]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> Open(OpenOrderRequest request, CancellationToken ct)
    {
        var response = await _orderService.OpenAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = response.Id }, response);
    }

    [HttpPost("{id:guid}/items")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> AddItem(Guid id, AddOrderItemRequest request, CancellationToken ct) =>
        Ok(await _orderService.AddItemAsync(id, request, ct));

    [HttpPatch("{id:guid}/items/{itemId:guid}")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> UpdateItemQuantity(Guid id, Guid itemId, UpdateOrderItemQuantityRequest request, CancellationToken ct) =>
        Ok(await _orderService.UpdateItemQuantityAsync(id, itemId, request, ct));

    [HttpPut("{id:guid}/items/{itemId:guid}")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> UpdateItem(Guid id, Guid itemId, UpdateOrderItemRequest request, CancellationToken ct) =>
        Ok(await _orderService.UpdateItemAsync(id, itemId, request, ct));

    [HttpPost("{id:guid}/items/move")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> MoveItems(Guid id, MoveOrderItemsRequest request, CancellationToken ct) =>
        Ok(await _orderService.MoveItemsAsync(id, request, ct));

    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> RemoveItem(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.RemoveItemAsync(id, itemId, ct));

    [HttpPost("{id:guid}/send")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> SendRound(Guid id, CancellationToken ct) =>
        Ok(await _orderService.SendRoundAsync(id, ct));

    [HttpPost("{id:guid}/fire-next")]
    [Authorize(Roles = FireRoles)]
    public async Task<ActionResult<OrderResponse>> FireNextCourse(Guid id, CancellationToken ct) =>
        Ok(await _orderService.FireNextCourseAsync(id, ct));

    [HttpPost("{id:guid}/items/{itemId:guid}/serve")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> ServeItem(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.MarkItemServedAsync(id, itemId, ct));

    [HttpPost("{id:guid}/items/{itemId:guid}/undo-serve")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> UndoServeItem(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.UndoItemServedAsync(id, itemId, ct));

    [HttpPost("{id:guid}/items/{itemId:guid}/cancel")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> CancelItem(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.CancelItemAsync(id, itemId, ct));

    [HttpPost("{id:guid}/close")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> Close(Guid id, CancellationToken ct) =>
        Ok(await _orderService.CloseAsync(id, ct));

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> Cancel(Guid id, CancellationToken ct) =>
        Ok(await _orderService.CancelAsync(id, ct));

    // Manager only: cancels everything that was not served, with a reason
    [HttpPost("{id:guid}/void")]
    [Authorize(Roles = nameof(UserRole.Manager))]
    public async Task<ActionResult<OrderResponse>> Void(Guid id, VoidOrderRequest request, CancellationToken ct) =>
        Ok(await _orderService.VoidAsync(id, request, ct));

    [HttpPost("{id:guid}/payments")]
    [Authorize(Roles = FloorRoles)]
    public async Task<ActionResult<OrderResponse>> Pay(Guid id, TakePaymentRequest request, CancellationToken ct) =>
        Ok(await _orderService.PayAsync(id, request, ct));

    [HttpGet("{id:guid}/receipt")]
    [Authorize(Roles = ReceiptRoles)]
    public async Task<ActionResult<ReceiptResponse>> GetReceipt(Guid id, CancellationToken ct) =>
        Ok(await _receiptService.GetAsync(id, ct));

    [HttpPost("{id:guid}/items/{itemId:guid}/start")]
    [Authorize(Roles = ProductionRoles)]
    public async Task<ActionResult<OrderResponse>> StartItem(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.StartItemAsync(id, itemId, ct));

    [HttpPost("{id:guid}/items/{itemId:guid}/ready")]
    [Authorize(Roles = ProductionRoles)]
    public async Task<ActionResult<OrderResponse>> MarkItemReady(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.MarkItemReadyAsync(id, itemId, ct));

    // Bump: the items the screen showed, so one that arrives in the same moment isn't bumped unseen
    [HttpPost("{id:guid}/items/ready")]
    [Authorize(Roles = ProductionRoles)]
    public async Task<ActionResult<OrderResponse>> MarkItemsReady(Guid id, MarkItemsReadyRequest request, CancellationToken ct) =>
        Ok(await _orderService.MarkItemsReadyAsync(id, request, ct));

    [HttpPost("{id:guid}/items/{itemId:guid}/undo-ready")]
    [Authorize(Roles = ProductionRoles)]
    public async Task<ActionResult<OrderResponse>> UndoReadyItem(Guid id, Guid itemId, CancellationToken ct) =>
        Ok(await _orderService.UndoItemReadyAsync(id, itemId, ct));
}