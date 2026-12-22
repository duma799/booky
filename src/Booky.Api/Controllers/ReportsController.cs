using Booky.Api.Auth;
using Booky.Api.DTO.Reports;
using Booky.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Booky.Api.Controllers;

[ApiController]
[Authorize(Policy = BookyPolicies.Reports)]
[Route("api/reports")]
public sealed class ReportsController(
    ReportService reportService,
    IAuthorizationService authorizationService) : ControllerBase
{
    [HttpGet("sales-by-store")]
    public Task<IActionResult> SalesByStore([FromQuery] ReportQuery query) =>
        BuildAsync(query, reportService.SalesByStoreAsync);

    [HttpGet("top-books")]
    public Task<IActionResult> TopBooks([FromQuery] ReportQuery query) =>
        BuildAsync(query, (period, storeId) => reportService.TopBooksAsync(period, storeId, query.Limit));

    [HttpGet("sales-by-seller")]
    public Task<IActionResult> SalesBySeller([FromQuery] ReportQuery query) =>
        BuildAsync(query, reportService.SalesBySellerAsync);

    [HttpGet("revenue-by-day")]
    public Task<IActionResult> RevenueByDay([FromQuery] ReportQuery query) =>
        BuildAsync(query, reportService.RevenueByDayAsync);

    private async Task<IActionResult> BuildAsync<T>(
        ReportQuery query, Func<ReportPeriod, int?, Task<List<T>>> report)
    {
        var storeId = query.StoreId;
        if (!User.IsInRole(BookyRoles.SuperUser))
        {
            storeId ??= int.TryParse(User.FindFirst(BookyClaims.StoreId)?.Value, out var ownStoreId)
                ? ownStoreId
                : null;
            if (storeId is null)
            {
                return Forbid();
            }
        }

        if (storeId is not null
            && !(await authorizationService.AuthorizeAsync(User, storeId.Value, new StoreAccessRequirement())).Succeeded)
        {
            return Forbid();
        }

        var period = ReportPeriod.Resolve(query);
        var items = await report(period, storeId);
        return Ok(new ReportResponse<T>(period.From, period.To, storeId, items));
    }
}
