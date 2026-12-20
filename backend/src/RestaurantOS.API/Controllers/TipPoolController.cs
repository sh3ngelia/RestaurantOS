using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Tips;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.API.Controllers;

[ApiController]
[Route("api/settings/tip-pool")]
[Authorize(Roles = $"{nameof(UserRole.Manager)},{nameof(UserRole.Accountant)}")]
public class TipPoolController : ControllerBase
{
    private readonly ITipPoolService _tipPoolService;

    public TipPoolController(ITipPoolService tipPoolService)
    {
        _tipPoolService = tipPoolService;
    }

    [HttpGet]
    public async Task<ActionResult<TipPoolResponse>> Get(CancellationToken ct) =>
        Ok(await _tipPoolService.GetAsync(ct));

    [HttpPut]
    [Authorize(Roles = nameof(UserRole.Manager))]
    public async Task<ActionResult<TipPoolResponse>> Update(UpdateTipPoolRequest request, CancellationToken ct) =>
        Ok(await _tipPoolService.UpdateAsync(request, ct));
}
