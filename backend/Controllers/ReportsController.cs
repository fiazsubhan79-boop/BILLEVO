using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

// [ApiController] = enables API features; [Route] = base URL is /api/reports
// ControllerBase = built-in ASP.NET class for returning HTTP responses like Ok() and BadRequest()
[ApiController]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly ReportManager _reportManager;

    // Default constructor: creates its own ReportManager object
    public ReportsController()
    {
        _reportManager = new ReportManager();
    }

    // Parameterized constructor: receives ReportManager from ASP.NET Dependency Injection
    public ReportsController(ReportManager reportManager)
    {
        _reportManager = reportManager;
    }

    // [HttpGet] = handles GET /api/reports/monthly/5?year=2026&month=12
    // [FromQuery] = reads optional values from the URL (?year=...&month=...)
    [HttpGet("monthly/{userId}")]
    public async Task<IActionResult> GetMonthlyReport(int userId, [FromQuery] int? year, [FromQuery] int? month)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        // ?? (null-coalescing): if year/month is not given in URL, use current year/month
        int targetYear = year ?? DateTime.Now.Year;
        int targetMonth = month ?? DateTime.Now.Month;

        if (targetMonth < 1 || targetMonth > 12)
            return BadRequest(new { ok = false, error = "Month must be between 1 and 12." });

        string report = await _reportManager.GenerateMonthlyReportAsync(userId, targetYear, targetMonth);
        return Ok(new { ok = true, year = targetYear, month = targetMonth, report });
    }

    // [HttpGet] = handles GET /api/reports/yearly/5?year=2026
    [HttpGet("yearly/{userId}")]
    public async Task<IActionResult> GetYearlyReport(int userId, [FromQuery] int? year)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        // ?? : if year is omitted, default to the current year
        int targetYear = year ?? DateTime.Now.Year;

        string report = await _reportManager.GenerateYearlyReportAsync(userId, targetYear);
        return Ok(new { ok = true, year = targetYear, report });
    }
}
