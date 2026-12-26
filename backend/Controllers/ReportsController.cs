using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

// Inheritance: ControllerBase
[ApiController]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly ReportManager _reportManager;

    // Dependency Injection (Composition)
    public ReportsController(ReportManager reportManager)
    {
        _reportManager = reportManager;
    }

    // Function: generate monthly report
    [HttpGet("monthly/{userId}")]
    public async Task<IActionResult> GetMonthlyReport(int userId, [FromQuery] int? year, [FromQuery] int? month)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        int targetYear = year ?? DateTime.Now.Year;
        int targetMonth = month ?? DateTime.Now.Month;

        if (targetMonth < 1 || targetMonth > 12)
            return BadRequest(new { ok = false, error = "Month must be between 1 and 12." });

        string report = await _reportManager.GenerateMonthlyReportAsync(userId, targetYear, targetMonth);
        return Ok(new { ok = true, year = targetYear, month = targetMonth, report });
    }

    // Function: generate yearly report
    [HttpGet("yearly/{userId}")]
    public async Task<IActionResult> GetYearlyReport(int userId, [FromQuery] int? year)
    {
        if (userId <= 0)
            return BadRequest(new { ok = false, error = "Invalid userId." });

        int targetYear = year ?? DateTime.Now.Year;

        string report = await _reportManager.GenerateYearlyReportAsync(userId, targetYear);
        return Ok(new { ok = true, year = targetYear, report });
    }
}
