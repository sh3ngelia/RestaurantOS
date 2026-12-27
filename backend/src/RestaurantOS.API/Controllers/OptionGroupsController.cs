using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Menu;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.API.Controllers;

// Everyone else gets the groups with the dishes that use them.
[ApiController]
[Route("api/menu/option-groups")]
[Authorize(Roles = nameof(UserRole.Manager))]
public class OptionGroupsController : ControllerBase
{
    private readonly IOptionGroupService _groupService;

    public OptionGroupsController(IOptionGroupService groupService)
    {
        _groupService = groupService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OptionGroupResponse>>> GetAll(CancellationToken ct) =>
        Ok(await _groupService.GetAllAsync(ct));

    [HttpPost]
    [ProducesResponseType<OptionGroupResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OptionGroupResponse>> Create(SaveOptionGroupRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await _groupService.CreateAsync(request, ct));

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OptionGroupResponse>> Update(Guid id, SaveOptionGroupRequest request, CancellationToken ct) =>
        Ok(await _groupService.UpdateAsync(id, request, ct));

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await _groupService.DeleteAsync(id, ct);
        return NoContent();
    }
}
