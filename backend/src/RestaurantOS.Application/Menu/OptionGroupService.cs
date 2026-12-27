using FluentValidation;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Menu;

public class OptionGroupService : IOptionGroupService
{
    private readonly IOptionGroupRepository _groupRepository;
    private readonly IMenuItemRepository _itemRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IKitchenNotifier _notifier;
    private readonly IValidator<SaveOptionGroupRequest> _validator;

    public OptionGroupService(
        IOptionGroupRepository groupRepository,
        IMenuItemRepository itemRepository,
        IUnitOfWork unitOfWork,
        IKitchenNotifier notifier,
        IValidator<SaveOptionGroupRequest> validator)
    {
        _groupRepository = groupRepository;
        _itemRepository = itemRepository;
        _unitOfWork = unitOfWork;
        _notifier = notifier;
        _validator = validator;
    }

    public async Task<IReadOnlyList<OptionGroupResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var groups = await _groupRepository.GetAllAsync(cancellationToken);
        return groups.Select(g => g.ToResponse()).ToList();
    }

    public async Task<OptionGroupResponse> CreateAsync(SaveOptionGroupRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(request, null, cancellationToken);

        var group = new OptionGroup(request.Name, request.MinChoices, request.MaxChoices, request.DisplayOrder, ToDetails(request));
        _groupRepository.Add(group);

        return await SaveAsync(group, cancellationToken);
    }

    public async Task<OptionGroupResponse> UpdateAsync(Guid id, SaveOptionGroupRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateAsync(request, id, cancellationToken);
        var group = await GetGroupOrThrowAsync(id, cancellationToken);

        group.Update(request.Name, request.MinChoices, request.MaxChoices, request.DisplayOrder, ToDetails(request));

        if (group.IsRequired)
        {
            var offering = await _groupRepository.GetNamesOfferingAsync(group.MenuItems.Select(i => i.Id).ToList(), cancellationToken);
            if (offering.Count > 0)
                throw new ConflictException(
                    $"'{group.Name}' can't be required: a dish that uses it is a side in {string.Join(", ", offering)}, and nobody is asked there.");
        }

        return await SaveAsync(group, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var group = await GetGroupOrThrowAsync(id, cancellationToken);

        if (group.MenuItems.Count > 0)
            throw new ConflictException($"Cannot delete '{group.Name}': {group.MenuItems.Count} dish(es) still use it.");

        group.SoftDelete();

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.MenuChangedAsync(cancellationToken);
    }

    private async Task ValidateAsync(SaveOptionGroupRequest request, Guid? id, CancellationToken cancellationToken)
    {
        await _validator.ValidateAndThrowAsync(request, cancellationToken);

        if (await _groupRepository.ExistsByNameAsync(request.Name, id, cancellationToken))
            throw new ConflictException($"Option group '{request.Name.Trim()}' already exists.");

        // Tracked from here on, which also fills in the side of every new option.
        var sideIds = request.Options.Select(o => o.SideMenuItemId).OfType<Guid>().Distinct().ToList();
        var sides = (await _itemRepository.GetByIdsAsync(sideIds, cancellationToken)).ToDictionary(i => i.Id);

        foreach (var sideId in sideIds)
        {
            if (!sides.TryGetValue(sideId, out var side))
                throw new NotFoundException("Menu item", sideId);

            if (side.OptionGroups.FirstOrDefault(g => g.IsRequired) is { } required)
                throw new DomainException($"{side.Name} needs a choice of its own ({required.Name}), so it can't be a side.");
        }
    }

    private async Task<OptionGroupResponse> SaveAsync(OptionGroup group, CancellationToken cancellationToken)
    {
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notifier.MenuChangedAsync(cancellationToken);
        return group.ToResponse();
    }

    private async Task<OptionGroup> GetGroupOrThrowAsync(Guid id, CancellationToken cancellationToken) =>
        await _groupRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Option group", id);

    private static List<OptionDetails> ToDetails(SaveOptionGroupRequest request) =>
        request.Options
            .Select(o => new OptionDetails(o.Id, o.Name, o.Surcharge, o.Allergens.ToFlags(), o.SideMenuItemId))
            .ToList();
}
