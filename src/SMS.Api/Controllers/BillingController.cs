using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Domain.Enums;
using SMS.Infrastructure.Billing;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/billing")]
public class BillingController : ControllerBase
{
    private readonly BillingService _svc;
    public BillingController(BillingService svc) => _svc = svc;

    public record LineDto(string Description, decimal Amount, int? FeeTypeId);
    public record InvoiceDto(int StudentId, int? TermId, DateOnly DueDate, List<LineDto> Lines);
    public record PayDto(decimal Amount, PaymentMethod Method, string? Reference);
    public record ScholarshipDto(int StudentId, string Name, string? Sponsor, decimal Amount, int? TermId);
    public record PlanDto(int StudentId, decimal Total, int Installments, DateOnly FirstDue, int IntervalDays);
    public record LateFeeDto(int StudentId, decimal Amount, string? Description);

    [HttpGet("students/{studentId:int}/account"), HasPermission("billing.read")]
    public async Task<IActionResult> Account(int studentId, CancellationToken ct) => Ok(await _svc.AccountAsync(studentId, ct));

    [HttpPost("invoices"), HasPermission("billing.manage")]
    public async Task<IActionResult> CreateInvoice(InvoiceDto d, CancellationToken ct)
        => Ok(await _svc.CreateInvoiceAsync(d.StudentId, d.TermId, d.DueDate, d.Lines.Select(l => new InvoiceLineInput(l.Description, l.Amount, l.FeeTypeId)), ct));

    [HttpPost("invoices/{id:int}/issue"), HasPermission("billing.manage")]
    public async Task<IActionResult> Issue(int id, CancellationToken ct) => Ok(await _svc.IssueInvoiceAsync(id, ct));

    [HttpPost("invoices/{id:int}/pay"), HasPermission("billing.manage")]
    public async Task<IActionResult> PayInvoice(int id, PayDto d, CancellationToken ct) { await _svc.PayInvoiceAsync(id, d.Amount, d.Method, d.Reference, ct); return NoContent(); }

    [HttpPost("scholarships"), HasPermission("billing.manage")]
    public async Task<IActionResult> Scholarship(ScholarshipDto d, CancellationToken ct)
        => Ok(await _svc.AwardScholarshipAsync(d.StudentId, d.Name, d.Sponsor, d.Amount, d.TermId, ct));

    [HttpPost("plans"), HasPermission("billing.manage")]
    public async Task<IActionResult> Plan(PlanDto d, CancellationToken ct)
        => Ok(await _svc.CreatePlanAsync(d.StudentId, d.Total, d.Installments, d.FirstDue, d.IntervalDays, ct));

    [HttpPost("installments/{id:int}/pay"), HasPermission("billing.manage")]
    public async Task<IActionResult> PayInstallment(int id, PayDto d, CancellationToken ct) { await _svc.PayInstallmentAsync(id, d.Method, d.Reference, ct); return NoContent(); }

    [HttpPost("late-fee"), HasPermission("billing.manage")]
    public async Task<IActionResult> LateFee(LateFeeDto d, CancellationToken ct) => Ok(await _svc.ApplyLateFeeAsync(d.StudentId, d.Amount, d.Description, ct));

    [HttpPost("students/{studentId:int}/evaluate-holds"), HasPermission("billing.manage")]
    public async Task<IActionResult> EvaluateHolds(int studentId, CancellationToken ct) => Ok(new { held = await _svc.EvaluateHoldsAsync(studentId, ct) });
}
