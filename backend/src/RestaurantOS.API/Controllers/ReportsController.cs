using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Reports;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.API.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController : ControllerBase
{
    private const string ReportRoles = $"{nameof(UserRole.Accountant)},{nameof(UserRole.Manager)}";
    private const string SummaryRoles = $"{nameof(UserRole.Waiter)},{nameof(UserRole.Accountant)},{nameof(UserRole.Manager)}";
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    // worked: who worked that day, repeated per person. Left out, the people who took payments count as working.
    [HttpGet("daily")]
    [Authorize(Roles = ReportRoles)]
    public async Task<ActionResult<DailyReportResponse>> GetDaily([FromQuery] DateOnly? date, [FromQuery] Guid[] worked, CancellationToken ct) =>
        Ok(await _reportService.GetDailyAsync(date, Request.Query.ContainsKey("worked") ? worked : null, ct));

    [HttpGet("today")]
    [Authorize(Roles = SummaryRoles)]
    public async Task<ActionResult<DaySummaryResponse>> GetTodaySummary(CancellationToken ct) =>
        Ok(await _reportService.GetTodaySummaryAsync(ct));
}
