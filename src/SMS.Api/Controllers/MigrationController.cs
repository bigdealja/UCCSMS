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

    /// <summary>One column of an import file: its exact header name, a short hint, and an example value.</summary>
    public sealed record Col(string Name, string Hint, string Example);
    /// <summary>One import file, its load order position implied by array order.</summary>
    public sealed record FileSpec(string File, bool Required, Col[] Fields)
    {
        public string[] Columns => Array.ConvertAll(Fields, f => f.Name);
    }

    // The CSV files an import/legacy export may contain, in load order, with the columns each expects.
    // This is the single source of truth for the importer, the UI guide, and the downloadable templates.
    static readonly FileSpec[] Spec =
    {
        new("campuses.csv", false, new Col[] {
            new("code", "Unique campus code", "MAIN"),
            new("name", "Campus name", "Kingston Main Campus"),
        }),
        new("schools.csv", false, new Col[] {
            new("code", "Unique school/faculty code", "SCI"),
            new("name", "School / faculty name", "School of Science & Technology"),
            new("campuscode", "Campus code from campuses.csv", "MAIN"),
        }),
        new("programmes.csv", false, new Col[] {
            new("code", "Unique programme code", "BSC-CS"),
            new("name", "Programme name", "BSc Computer Science"),
            new("schoolcode", "School code from schools.csv", "SCI"),
            new("creditsrequired", "Total credits to graduate (whole number)", "120"),
            new("level", "Bachelors | Masters | Diploma | Associate", "Bachelors"),
        }),
        new("terms.csv", false, new Col[] {
            new("name", "Term name", "Semester 1"),
            new("year", "Academic year (whole number)", "2026"),
            new("type", "Semester | Trimester | Summer | Intersession", "Semester"),
            new("startdate", "Start date (YYYY-MM-DD)", "2026-09-01"),
            new("enddate", "End date (YYYY-MM-DD)", "2026-12-15"),
            new("isactive", "true or false", "true"),
        }),
        new("courses.csv", false, new Col[] {
            new("code", "Unique course code", "CS101"),
            new("title", "Course title", "Introduction to Programming"),
            new("credits", "Credit hours (whole number)", "3"),
            new("programmecode", "Programme code from programmes.csv", "BSC-CS"),
        }),
        new("students.csv", false, new Col[] {
            new("studentnumber", "Unique student number", "20260001"),
            new("firstname", "First name", "Ada"),
            new("lastname", "Last name", "Lovelace"),
            new("email", "Email address", "ada.lovelace@stu.ucc.edu.jm"),
            new("dateofbirth", "Date of birth (YYYY-MM-DD)", "2004-05-12"),
            new("status", "Active | Inactive | Graduated | Withdrawn | Suspended | Applicant", "Active"),
            new("programmecode", "Programme code from programmes.csv", "BSC-CS"),
        }),
        new("enrollments.csv", false, new Col[] {
            new("studentnumber", "Student number from students.csv", "20260001"),
            new("coursecode", "Course code from courses.csv", "CS101"),
            new("termname", "Term name from terms.csv", "Semester 1"),
            new("termyear", "Term year from terms.csv", "2026"),
            new("lettergrade", "Final letter grade (optional)", "A"),
            new("courseworkmark", "Coursework mark 0-100 (optional)", "78"),
            new("finalexammark", "Final exam mark 0-100 (optional)", "85"),
        }),
        new("feetypes.csv", false, new Col[] {
            new("code", "Unique fee-type code", "TUITION"),
            new("name", "Fee name", "Tuition"),
            new("defaultamount", "Default amount (decimal)", "150000.00"),
            new("distributioncode", "GL / distribution code (optional)", "4000-TUIT"),
        }),
        new("finance.csv", false, new Col[] {
            new("studentnumber", "Student number from students.csv", "20260001"),
            new("reference", "Unique transaction reference", "INV-2026-000123"),
            new("feetypecode", "Fee-type code from feetypes.csv (optional)", "TUITION"),
            new("type", "Charge | Payment | Refund | Adjustment", "Charge"),
            new("amount", "Amount (decimal, always positive)", "150000.00"),
            new("method", "Cash | Card | BankTransfer | Cheque | Scholarship | Waiver | Other", "BankTransfer"),
            new("description", "Line description", "Tuition — Semester 1 2026"),
            new("postedutc", "Posted date/time (ISO 8601)", "2026-09-05T10:30:00Z"),
            new("termname", "Term name (optional)", "Semester 1"),
            new("termyear", "Term year (optional)", "2026"),
        }),
        new("leads.csv", false, new Col[] {
            new("externalref", "Unique lead reference", "LEAD-00042"),
            new("firstname", "First name", "Jordan"),
            new("lastname", "Last name", "Brown"),
            new("email", "Email address", "jordan.brown@example.com"),
            new("phone", "Phone (optional)", "+1-876-555-0142"),
            new("source", "Lead source (optional)", "Website"),
            new("status", "New | Contacted | Qualified | ApplicationStarted | Converted | Lost", "Contacted"),
            new("programmecode", "Programme of interest (optional)", "BSC-CS"),
            new("assignedto", "Assigned officer username (optional)", "officer.jane"),
        }),
        new("applications.csv", false, new Col[] {
            new("applicationnumber", "Unique application number", "APP-2026-00017"),
            new("firstname", "First name", "Jordan"),
            new("lastname", "Last name", "Brown"),
            new("email", "Email address", "jordan.brown@example.com"),
            new("dateofbirth", "Date of birth (YYYY-MM-DD)", "2005-02-20"),
            new("programmecode", "Programme code from programmes.csv", "BSC-CS"),
            new("intaketermname", "Intake term name (optional)", "Semester 1"),
            new("intaketermyear", "Intake term year (optional)", "2026"),
            new("status", "Submitted | UnderReview | Decided | Withdrawn", "Submitted"),
            new("decision", "Offer | Reject | Waitlist (optional)", "Offer"),
            new("assignedofficer", "Assigned officer username (optional)", "officer.jane"),
            new("decidedby", "Decided-by username (optional)", "registrar.sam"),
            new("submittedutc", "Submitted date/time (ISO 8601)", "2026-07-01T09:00:00Z"),
            new("decidedutc", "Decided date/time (ISO 8601, optional)", "2026-07-20T14:00:00Z"),
            new("leadexternalref", "Originating lead reference (optional)", "LEAD-00042"),
        }),
    };
    static readonly HashSet<string> Known = Spec.Select(s => s.File).ToHashSet();

    /// <summary>The files/columns an import should provide, with hints and examples, so the UI can guide
    /// the upload and generate blank templates.</summary>
    [HttpGet("spec"), HasPermission("migration.run")]
    public ActionResult<object> GetSpec() =>
        Ok(Spec.Select(s => new
        {
            file = s.File,
            required = s.Required,
            columns = s.Columns,
            fields = s.Fields.Select(f => new { name = f.Name, hint = f.Hint, example = f.Example }),
        }));

    /// <summary>Download a single CSV template: the header row plus one commented-out example row
    /// (prefixed with '#', so it imports nothing until the user removes the '#'). Safe to upload as-is —
    /// it imports zero rows. Fill it in a spreadsheet, then upload via "Run".</summary>
    [HttpGet("templates/{file}"), HasPermission("migration.run")]
    public ActionResult DownloadTemplate(string file)
    {
        var name = Path.GetFileName(file).Trim().ToLowerInvariant();
        var spec = Spec.FirstOrDefault(s => s.File == name);
        if (spec is null) return NotFound($"Unknown template '{file}'. Known: {string.Join(", ", Known.OrderBy(x => x))}.");
        return File(System.Text.Encoding.UTF8.GetBytes(TemplateCsv(spec)), "text/csv", name);
    }

    /// <summary>Download every blank CSV template plus a README of the columns, as a single zip.</summary>
    [HttpGet("templates.zip"), HasPermission("migration.run")]
    public ActionResult DownloadAllTemplates()
    {
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var s in Spec)
            {
                var entry = zip.CreateEntry(s.File, System.IO.Compression.CompressionLevel.Optimal);
                using var w = new StreamWriter(entry.Open(), new System.Text.UTF8Encoding(false));
                w.Write(TemplateCsv(s));
            }
            var readme = zip.CreateEntry("README.txt", System.IO.Compression.CompressionLevel.Optimal);
            using var rw = new StreamWriter(readme.Open(), new System.Text.UTF8Encoding(false));
            rw.Write(BuildReadme());
        }
        return File(ms.ToArray(), "application/zip", "uccsms-import-templates.zip");
    }

    // A template = header row + one example row, commented out with a leading '#'. The importer skips
    // '#' lines, so the file imports nothing until the user removes the '#' (or replaces it with their
    // own rows). This shows the exact format for every column while staying safe to upload as-is.
    static string TemplateCsv(FileSpec s)
    {
        var header = string.Join(",", s.Fields.Select(f => CsvCell(f.Name)));
        var example = "#" + string.Join(",", s.Fields.Select(f => CsvCell(f.Example)));
        return header + "\r\n" + example + "\r\n";
    }
    static string CsvCell(string v) =>
        v.Contains(',') || v.Contains('"') || v.Contains('\n') ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    static string BuildReadme()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("UCCSMS — bulk import templates");
        sb.AppendLine("==============================");
        sb.AppendLine();
        sb.AppendLine("Each template has the header row plus one EXAMPLE row that starts with '#'.");
        sb.AppendLine("Lines starting with '#' are ignored on import, so a template is safe to upload");
        sb.AppendLine("as-is (it imports zero rows). To use the example, remove the leading '#' and edit");
        sb.AppendLine("the values; or add your own rows beneath the header and delete the example line.");
        sb.AppendLine();
        sb.AppendLine("Fill each CSV in a spreadsheet (keep the header row exactly as given), then upload");
        sb.AppendLine("the files together on the Data Import page. Run a dry run first to preview the");
        sb.AppendLine("reconciliation report; the import is idempotent, so re-running is safe.");
        sb.AppendLine("Load files in this order (later files reference codes from earlier ones):");
        sb.AppendLine();
        foreach (var s in Spec)
        {
            sb.AppendLine($"{s.File}{(s.Required ? "  (required)" : "")}");
            foreach (var f in s.Fields)
                sb.AppendLine($"    {f.Name,-18}  {f.Hint}   e.g. {f.Example}");
            sb.AppendLine();
        }
        return sb.ToString();
    }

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
