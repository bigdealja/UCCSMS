using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Infrastructure.Reporting;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/reports")]
public class ReportsController : ControllerBase
{
    private readonly ReportingService _svc;
    public ReportsController(ReportingService svc) => _svc = svc;

    [HttpGet("overview"), HasPermission("reports.read")]
    public async Task<IActionResult> Overview([FromQuery] int? termId, CancellationToken ct) => Ok(await _svc.OverviewAsync(termId, ct));

    [HttpGet("export/enrolment.csv"), HasPermission("reports.read")]
    public async Task<IActionResult> Enrolment(CancellationToken ct)
        => File(System.Text.Encoding.UTF8.GetBytes(await _svc.EnrolmentCsvAsync(ct)), "text/csv", "enrolment.csv");

    [HttpGet("export/pass-rates.csv"), HasPermission("reports.read")]
    public async Task<IActionResult> PassRates([FromQuery] int? termId, CancellationToken ct)
        => File(System.Text.Encoding.UTF8.GetBytes(await _svc.PassRatesCsvAsync(termId, ct)), "text/csv", "pass-rates.csv");

    [HttpGet("export/graduates.csv"), HasPermission("reports.read")]
    public async Task<IActionResult> Graduates(CancellationToken ct)
        => File(System.Text.Encoding.UTF8.GetBytes(await _svc.GraduatesCsvAsync(ct)), "text/csv", "graduates.csv");
}
