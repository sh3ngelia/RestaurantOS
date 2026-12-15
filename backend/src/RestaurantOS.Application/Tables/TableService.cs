using FluentValidation;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using RestaurantOS.Application.Reservations;

namespace RestaurantOS.Application.Tables;

public class TableService : ITableService
{
    private readonly IReservationRepository _reservationRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly ITableRepository _tableRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IKitchenNotifier _notifier;
    private readonly IValidator<CreateTableRequest> _createValidator;
    private readonly IValidator<UpdateTableRequest> _updateValidator;
    private readonly TimeProvider _timeProvider;

    public TableService(
    ITableRepository tableRepository,
    IReservationRepository reservationRepository,
    IOrderRepository orderRepository,
    IUnitOfWork unitOfWork,
    IKitchenNotifier notifier,
    IValidator<CreateTableRequest> createValidator,
    IValidator<UpdateTableRequest> updateValidator,
    TimeProvider timeProvider)
    {
        _tableRepository = tableRepository;
        _reservationRepository = reservationRepository;
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
        _notifier = notifier;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<TableResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        var tables = await _tableRepository.GetAllAsync(cancellationToken);

        var upcoming = await _reservationRepository.GetConfirmedBetweenAsync(
            now - ReservationPolicy.LateGrace,
            now + ReservationPolicy.LookAhead,
            cancellationToken);

        var nextByTable = upcoming
            .GroupBy(r => r.TableId)
            .ToDictionary(g => g.Key, g => g.First());

        return tables.Select(table =>
        {
            nextByTable.TryGetValue(table.Id, out var next);

            var info = next is null
                ? null
                : new TableReservationInfo(next.Id, next.ReservationTime, next.GuestName, next.GuestCount, next.ReservationTime < now);

            return table.ToResponse(GetEffectiveStatus(table, next, now), info);
        }).ToList();
    }

    private static TableStatus GetEffectiveStatus(Table table, Domain.Entities.Reservation? next, DateTime now)
    {
        if (table.Status != TableStatus.Available)
            return table.Status;

        if (next is not null && next.ReservationTime <= now + ReservationPolicy.HoldBefore)
            return TableStatus.Reserved;

        return TableStatus.Available;
    }
    public async Task<TableResponse> CreateAsync(CreateTableRequest request, CancellationToken cancellationToken = default)
    {
        await _createValidator.ValidateAndThrowAsync(request, cancellationToken);

        if (await _tableRepository.ExistsByNumberAsync(request.TableNumber, cancellationToken: cancellationToken))
            throw new ConflictException($"Table {request.TableNumber} already exists.");

        var table = new Table(request.TableNumber, request.Capacity);
        _tableRepository.Add(table);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.FloorChangedAsync(cancellationToken);
        return table.ToResponse();
    }

    public async Task<TableResponse> UpdateAsync(Guid id, UpdateTableRequest request, CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var table = await GetTableOrThrowAsync(id, cancellationToken);

        if (await _tableRepository.ExistsByNumberAsync(request.TableNumber, id, cancellationToken))
            throw new ConflictException($"Table {request.TableNumber} already exists.");

        table.UpdateDetails(request.TableNumber, request.Capacity);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.FloorChangedAsync(cancellationToken);
        return table.ToResponse();
    }

    public Task<TableResponse> OccupyAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, t => t.Occupy(), cancellationToken);

    public Task<TableResponse> ReserveAsync(Guid id, CancellationToken cancellationToken = default) =>
        ChangeStatusAsync(id, t => t.Reserve(), cancellationToken);

    public async Task<TableResponse> FreeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var table = await GetTableOrThrowAsync(id, cancellationToken);

        // Guests are still on an open bill: clearing the table would let the host seat someone else there.
        if (await _orderRepository.HasOpenOrderForTableAsync(table.Id, cancellationToken))
            throw new ConflictException($"Table {table.TableNumber} still has an open order. Close or void it first.");

        table.Free();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.FloorChangedAsync(cancellationToken);
        return table.ToResponse();
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var table = await GetTableOrThrowAsync(id, cancellationToken);

        if (table.Status != TableStatus.Available)
            throw new ConflictException($"Table {table.TableNumber} is {table.Status.ToString().ToLower()} and cannot be deleted.");

        if (await _reservationRepository.HasUpcomingForTableAsync(table.Id, _timeProvider.GetUtcNow().UtcDateTime - ReservationPolicy.LateGrace, cancellationToken))
            throw new ConflictException($"Table {table.TableNumber} has upcoming reservations. Move or cancel them first.");

        table.SoftDelete();
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.FloorChangedAsync(cancellationToken);
    }

    private async Task<TableResponse> ChangeStatusAsync(
        Guid id,
        Action<Table> change,
        CancellationToken cancellationToken)
    {
        var table = await GetTableOrThrowAsync(id, cancellationToken);
        change(table);                                  
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.FloorChangedAsync(cancellationToken);
        return table.ToResponse();
    }

    private async Task<Table> GetTableOrThrowAsync(Guid id, CancellationToken cancellationToken) =>
        await _tableRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Table", id);
}