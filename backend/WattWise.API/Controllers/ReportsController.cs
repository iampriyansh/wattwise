using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WattWise.Infrastructure;

namespace WattWise.API.Controllers;

[ApiController, Route("api/reports"), Authorize]
public sealed class ReportsController(WattWiseDbContext db) : ControllerBase
{
    [HttpGet("scenarios.csv")]
    public async Task<IActionResult> ScenarioCsv(CancellationToken ct)
    {
        var query = db.Scenarios.AsNoTracking();
        if (!User.IsInRole("administrator")) query = query.Where(x => x.CreatedByUserId == User.FindFirstValue(ClaimTypes.NameIdentifier));
        var scenarios = await query.OrderByDescending(x => x.CreatedAt).Take(10_000).ToListAsync(ct);
        static string Escape(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
        var lines = new List<string> { "scenario_id,building_id,name,created_at_utc,approved,inputs_json,result_json" };
        lines.AddRange(scenarios.Select(x => string.Join(",", new[] { x.Id.ToString(), x.BuildingId.ToString(), Escape(x.Name), Escape(x.CreatedAt.ToString("O")), x.IsApproved.ToString(), Escape(x.InputsJson), Escape(x.ResultJson) })));
        return File(System.Text.Encoding.UTF8.GetBytes(string.Join('\n', lines)), "text/csv; charset=utf-8", "wattwise-scenarios.csv");
    }
}
