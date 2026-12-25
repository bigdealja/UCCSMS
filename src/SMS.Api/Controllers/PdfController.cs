using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Infrastructure.Pdf;
using SMS.Infrastructure.Audit;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PdfController : ControllerBase
{
    private readonly PdfService _pdf;
    private readonly IAuditLogger _audit;
    public PdfController(PdfService pdf, IAuditLogger audit) { _pdf = pdf; _audit = audit; }

    [SMS.Api.Auth.HasPermission("pdf.generate")]
    [HttpGet("transcript/{studentId:int}")]
    public async Task<IActionResult> Transcript(int studentId, CancellationToken ct)
    {
        try { await _audit.LogAccessAsync("Download", "Transcript", studentId.ToString(), ct: ct);
              return File(await _pdf.TranscriptAsync(studentId, ct), "application/pdf", $"transcript-{studentId}.pdf"); }
        catch (InvalidOperationException ex) { return NotFound(ex.Message); }
    }

    [SMS.Api.Auth.HasPermission("pdf.generate")]
    [HttpGet("certificate/{graduationApplicationId:int}")]
    public async Task<IActionResult> Certificate(int graduationApplicationId, CancellationToken ct)
    {
        try { await _audit.LogAccessAsync("Download", "Certificate", graduationApplicationId.ToString(), ct: ct);
              return File(await _pdf.CertificateAsync(graduationApplicationId, ct), "application/pdf", $"certificate-{graduationApplicationId}.pdf"); }
        catch (InvalidOperationException ex) { return NotFound(ex.Message); }
    }

    [SMS.Api.Auth.HasPermission("pdf.generate")]
    [HttpGet("id-card/{studentId:int}")]
    public async Task<IActionResult> IdCard(int studentId, CancellationToken ct)
    {
        try { await _audit.LogAccessAsync("Download", "StudentIdCard", studentId.ToString(), ct: ct);
              return File(await _pdf.StudentIdCardAsync(studentId, ct), "application/pdf", $"id-card-{studentId}.pdf"); }
        catch (InvalidOperationException ex) { return NotFound(ex.Message); }
    }

    [HttpGet("acceptance-letter/{applicationId:int}")]
    public async Task<IActionResult> AcceptanceLetter(int applicationId, CancellationToken ct)
    {
        try { return File(await _pdf.AcceptanceLetterAsync(applicationId, ct), "application/pdf", $"acceptance-{applicationId}.pdf"); }
        catch (InvalidOperationException ex) { return NotFound(ex.Message); }
    }
}
