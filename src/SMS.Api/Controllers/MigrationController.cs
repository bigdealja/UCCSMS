using Microsoft.AspNetCore.Mvc;
using SMS.Api.Auth;
using SMS.Infrastructure.DataMigration;
using SMS.Infrastructure.Persistence;

namespace SMS.Api.Controllers;

/// <summary>In-app driver for the legacy Aeorion data migration. A registrar/admin uploads the CSV
/// export, runs a dry run to see the reconciliation report, then applies it. The heavy lifting lives
/// in <see cref="MigrationRunner"/> (staged, idempotent, re-runnable); this controller only stages the
/// uploaded files and streams back the report.</summary>
[ApiController]
[Route("api/migration")]
public class MigrationController : ControllerBase
{
    private readonly SmsDbContext _db;
    public MigrationController(SmsDbContext db) => _db = db;

    // The CSV files a legacy export may contain, in load order, with the columns each expects.
    static readonly (string File, bool Required, string[] Columns)[] Spec =
    {
        ("campuses.csv",     false, new[] { "code", "name" }),
        ("schools.csv",      false, new[] { "code", "name", "campuscode" }),
        ("programmes.csv",   false, new[] { "code", "name", "schoolcode", "creditsrequired", "level" }),
        ("terms.csv",        false, new[] { "name", "year", "type", "startdate", "enddate", "isactive" }),
        ("courses.csv",      false, new[] { "code", "title", "credits", "programmecode" }),
        ("students.csv",     false, new[] { "studentnumber", "firstname", "lastname", "email", "dateofbirth", "status", "programmecode" }),
        ("enrollments.csv",  false, new[] { "studentnumber", "coursecode", "termname", "termyear", "lettergrade", "courseworkmark", "finalexammark" }),
        ("feetypes.csv",     false, new[] { "code", "name", "defaultamount", "distributioncode" }),
        ("finance.csv",      false, new[] { "studentnumber", "reference", "feetypecode", "type", "amount", "method", "description", "postedutc", "termname", "termyear" }),
        ("leads.csv",        false, new[] { "externalref", "firstname", "lastname", "email", "phone", "source", "status", "programmecode", "assignedto" }),
        ("applications.csv", false, new[] { "applicationnumber", "firstname", "lastname", "email", "dateofbirth", "programmecode", "intaketermname", "intaketermyear", "status", "decision", "assignedofficer", "decidedby", "submittedutc", "decidedutc", "leadexternalref" }),
    };
    static readonly HashSet<string> Known = Spec.Select(s => s.File).ToHashSet();

    /// <summary>The files/columns a legacy export should provide, so the UI can guide the upload.</summary>
    [HttpGet("spec"), HasPermission("migration.run")]
    public ActionResult<object> GetSpec() =>
        Ok(Spec.Select(s => new { file = s.File, required = s.Required, columns = s.Columns }));

    /// <summary>Stage the uploaded CSVs and run the migration. <c>apply=false</c> (default) is a dry
    /// run: nothing is written, only the reconciliation report is produced. <c>apply=true</c> writes.</summary>
    [HttpPost("run"), HasPermission("migration.run")]
    [RequestSizeLimit(64_000_000)]
    public async Task<ActionResult<object>> Run([FromForm] IFormFileCollection files, [FromForm] bool apply, CancellationToken ct)
    {
        if (files is null || files.Count == 0) return BadRequest("Upload at least one CSV from the Aeorion export.");

        var accepted = new List<string>();
        var ignored = new List<string>();
        var dir = Path.Combine(Path.GetTempPath(), "aeorion-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            foreach (var f in files)
            {
                // Map each upload to its canonical name by basename; ignore anything outside the known set
                // so a stray file can't be written to an arbitrary path.
                var name = Path.GetFileName(f.FileName).Trim().ToLowerInvariant();
                if (!Known.Contains(name)) { ignored.Add(f.FileName); continue; }
                await using var dst = System.IO.File.Create(Path.Combine(dir, name));
                await f.CopyToAsync(dst, ct);
                accepted.Add(name);
            }
            if (accepted.Count == 0)
                return BadRequest($"None of the uploaded files match the expected names ({string.Join(", ", Known.OrderBy(x => x))}).");

            var report = await new MigrationRunner(_db, new CsvLegacySource(dir)).RunAsync(dryRun: !apply, ct);
            return Ok(new
            {
                dryRun = report.DryRun,
                reconciled = report.Reconciled,
                acceptedFiles = accepted.OrderBy(x => x),
                ignoredFiles = ignored,
                results = report.Results.Select(r => new
                {
                    entity = r.Entity, source = r.Source, inserted = r.Inserted,
                    updated = r.Updated, skipped = r.Skipped, loaded = r.Loaded,
                    errors = r.Errors
                }),
                text = report.ToText(),
            });
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best-effort cleanup */ }
        }
    }
}
