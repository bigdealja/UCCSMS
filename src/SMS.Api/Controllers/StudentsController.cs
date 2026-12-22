using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMS.Api.Dtos;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Identity;
using SMS.Infrastructure.Persistence;

namespace SMS.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class StudentsController : ControllerBase
{
    private readonly SmsDbContext _db;
    private readonly IdentifierService _ids;
    public StudentsController(SmsDbContext db, IdentifierService ids) { _db = db; _ids = ids; }

    static StudentDto Map(Student s) =>
        new(s.Id, s.StudentNumber, s.FirstName, s.LastName, s.Email, s.Status.ToString(), s.ProgrammeId);

    /// <summary>Server-side paged, searchable student list — fast even on large tables.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<StudentDto>>> List(
        [FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 200);
        page = Math.Max(1, page);
        var query = _db.Students.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(s => s.StudentNumber.Contains(q) || s.FirstName.Contains(q) || s.LastName.Contains(q));

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(s => s.LastName).ThenBy(s => s.FirstName)
            .Skip((page - 1) * pageSize).Take(pageSize).Select(s => Map(s)).ToListAsync(ct);
        return Ok(new PagedResult<StudentDto>(items, total, page, pageSize));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentDto>> Get(int id, CancellationToken ct)
    {
        var s = await _db.Students.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return s is null ? NotFound() : Ok(Map(s));
    }

    [SMS.Api.Auth.HasPermission("students.write")]
    [HttpPost]
    public async Task<ActionResult<StudentDto>> Create(UpsertStudentDto dto, CancellationToken ct)
    {
        // Supplied number (e.g. an imported Aeorion ID) is preserved; a blank one is generated.
        var number = (dto.StudentNumber ?? "").Trim();
        if (number.Length == 0)
            number = await _ids.NextStudentNumberAsync(dto.IntakeYear ?? DateTime.UtcNow.Year, ct);
        else if (await _db.Students.IgnoreQueryFilters().AnyAsync(x => x.StudentNumber == number, ct))
            return Conflict($"Student number '{number}' already exists.");

        var s = new Student { StudentNumber = number };
        Apply(dto, s);
        // Auto-generate the institutional e-mail when none is given.
        if (string.IsNullOrWhiteSpace(s.Email))
            s.Email = await _ids.GenerateEmailAsync(s.FirstName, s.LastName, IdentityPopulation.Student, ct);
        _db.Students.Add(s);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = s.Id }, Map(s));
    }

    /// <summary>Bulk import (e.g. migrating from Aeorion). Each row keeps its supplied StudentNumber;
    /// rows without one get a fresh YYYYNNNN number. Blank e-mails are auto-generated. Returns the
    /// created rows with their assigned numbers and addresses; duplicates are skipped and reported.</summary>
    [SMS.Api.Auth.HasPermission("students.write")]
    [HttpPost("import")]
    public async Task<ActionResult<object>> Import(UpsertStudentDto[] rows, CancellationToken ct)
    {
        var created = new List<StudentDto>();
        var skipped = new List<object>();
        foreach (var dto in rows ?? Array.Empty<UpsertStudentDto>())
        {
            var number = (dto.StudentNumber ?? "").Trim();
            if (number.Length > 0 && await _db.Students.IgnoreQueryFilters().AnyAsync(x => x.StudentNumber == number, ct))
            { skipped.Add(new { number, reason = "already exists" }); continue; }
            if (number.Length == 0)
                number = await _ids.NextStudentNumberAsync(dto.IntakeYear ?? DateTime.UtcNow.Year, ct);

            var s = new Student { StudentNumber = number };
            Apply(dto, s);
            if (string.IsNullOrWhiteSpace(s.Email))
                s.Email = await _ids.GenerateEmailAsync(s.FirstName, s.LastName, IdentityPopulation.Student, ct);
            _db.Students.Add(s);
            await _db.SaveChangesAsync(ct);   // save per row so generated numbers/emails stay unique
            created.Add(Map(s));
        }
        return Ok(new { imported = created.Count, skippedCount = skipped.Count, created, skipped });
    }

    /// <summary>Preview the next student number for an intake year (for the UI's "auto" hint).</summary>
    [HttpGet("next-number")]
    public async Task<ActionResult<object>> NextNumber([FromQuery] int? year, CancellationToken ct)
        => Ok(new { number = await _ids.NextStudentNumberAsync(year ?? DateTime.UtcNow.Year, ct) });

    [SMS.Api.Auth.HasPermission("students.write")]
    [HttpPut("{id:int}")]
    public async Task<ActionResult<StudentDto>> Update(int id, UpsertStudentDto dto, CancellationToken ct)
    {
        var s = await _db.Students.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return NotFound();
        var existingEmail = s.Email;
        Apply(dto, s);
        // Keep the existing address if the form leaves e-mail blank; generate one only if there was none.
        if (string.IsNullOrWhiteSpace(s.Email))
            s.Email = existingEmail ?? await _ids.GenerateEmailAsync(s.FirstName, s.LastName, IdentityPopulation.Student, ct);
        await _db.SaveChangesAsync(ct);
        return Ok(Map(s));
    }

    [SMS.Api.Auth.HasPermission("students.write")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var s = await _db.Students.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (s is null) return NotFound();
        _db.Students.Remove(s);          // becomes a soft-delete in SaveChangesAsync
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    static void Apply(UpsertStudentDto dto, Student s)
    {
        s.FirstName = dto.FirstName;
        s.LastName = dto.LastName;
        s.Email = dto.Email;
        s.ProgrammeId = dto.ProgrammeId;
        s.Status = Enum.TryParse<StudentStatus>(dto.Status, true, out var st) ? st : StudentStatus.Applicant;
        s.DateOfBirth = DateOnly.TryParse(dto.DateOfBirth, out var d) ? d : null;
    }
}
