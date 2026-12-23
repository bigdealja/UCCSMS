using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMS.Api.Dtos;
using SMS.Domain.Enums;
using SMS.Infrastructure.Admissions;
using SMS.Infrastructure.Persistence;

namespace SMS.Api.Controllers;

/// <summary>The public, unauthenticated applicant portal: a prospective student can see what's on
/// offer, submit an application, then track it and respond to an offer — all without an account.
/// Tracking requires the application reference AND the e-mail on file, so one can't read another's
/// application. Everything submitted becomes an ordinary Lead + Application in the staff queue.</summary>
[ApiController]
[Route("api/apply")]
[AllowAnonymous]
public class ApplicantPortalController : ControllerBase
{
    private readonly ApplicantPortalService _svc;
    private readonly SmsDbContext _db;
    public ApplicantPortalController(ApplicantPortalService svc, SmsDbContext db) { _svc = svc; _db = db; }

    /// <summary>Programmes and upcoming intakes to populate the application form (public info).</summary>
    [HttpGet("options")]
    public async Task<ActionResult<object>> Options(CancellationToken ct)
    {
        var programmes = await _db.Programmes.AsNoTracking().OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Code, p.Name, Level = p.Level.ToString() }).ToListAsync(ct);
        // Current & future intakes only — never past terms.
        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        var intakes = await _db.Terms.AsNoTracking()
            .Where(t => t.EndDate >= today || t.IsActive)
            .OrderBy(t => t.StartDate)
            .Select(t => new { t.Id, t.Name, t.Year }).ToListAsync(ct);
        return Ok(new { programmes, intakes });
    }

    [HttpPost]
    public async Task<ActionResult<PublicApplyResultDto>> Apply(PublicApplyDto dto, CancellationToken ct)
    {
        try
        {
            DateOnly? dob = DateOnly.TryParse(dto.DateOfBirth, out var d) ? d : null;
            var app = await _svc.SubmitAsync(new ApplicantPortalService.SubmitRequest(
                dto.FirstName, dto.LastName, dto.Email, dto.Phone, dob,
                dto.ProgrammeId, dto.IntakeTermId, dto.IsMatureEntrant, dto.IsInternational, "Applicant Portal"), ct);
            return Ok(new PublicApplyResultDto(app.ApplicationNumber, app.Status.ToString()));
        }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }

    [HttpGet("status")]
    public async Task<ActionResult<PublicStatusDto>> Status([FromQuery] string number, [FromQuery] string email, CancellationToken ct)
    {
        var s = await _svc.GetStatusAsync(number, email, ct);
        return s is null
            ? NotFound("No application found for that reference and e-mail.")
            : Ok(new PublicStatusDto(s.ApplicationNumber, s.ApplicantName, s.ProgrammeName, s.IntakeName,
                s.Status, s.StatusLabel, s.NextStep, s.OfferOpen, s.OfferCategory, s.OfferResponse));
    }

    [HttpPost("offer-response")]
    public async Task<ActionResult<PublicStatusDto>> OfferResponse(PublicOfferResponseDto dto, CancellationToken ct)
    {
        if (!Enum.TryParse<OfferResponse>(dto.Response, true, out var r))
            return BadRequest("Choose accept, decline or defer.");
        try
        {
            var s = await _svc.RespondToOfferAsync(dto.ApplicationNumber, dto.Email, r, ct);
            return Ok(new PublicStatusDto(s.ApplicationNumber, s.ApplicantName, s.ProgrammeName, s.IntakeName,
                s.Status, s.StatusLabel, s.NextStep, s.OfferOpen, s.OfferCategory, s.OfferResponse));
        }
        catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
    }
}
