using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SMS.Domain.Enums;
using SMS.Infrastructure.AcademicRecords;
using SMS.Infrastructure.Grading;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Pdf;

/// <summary>Generates official PDF documents from data already in the system (transcripts,
/// acceptance letters). Uses QuestPDF under its Community licence — see the README; institutions
/// above the revenue threshold must hold a QuestPDF Professional licence.</summary>
public class PdfService
{
    private readonly SmsDbContext _db;
    private readonly GradingService _grading;
    private readonly AcademicRecordService _records;
    static PdfService() { QuestPDF.Settings.License = LicenseType.Community; }
    public PdfService(SmsDbContext db, GradingService grading, AcademicRecordService records) { _db = db; _grading = grading; _records = records; }

    public async Task<byte[]> TranscriptAsync(int studentId, CancellationToken ct = default)
    {
        var rec = await _records.BuildAsync(studentId, ct);

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Margin(40);
                page.Header().Column(h =>
                {
                    h.Item().Text("University of the Commonwealth Caribbean").Bold().FontSize(16);
                    h.Item().Text("Official Academic Transcript").FontSize(12).FontColor(Colors.Grey.Darken1);
                    h.Item().PaddingTop(4).LineHorizontal(1);
                });
                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Item().Text($"Student: {rec.Name}");
                    col.Item().Text($"Student Number: {rec.StudentNumber}");
                    col.Item().Text($"Programme: {rec.Programme} ({rec.Level})");

                    foreach (var term in rec.Terms)
                    {
                        col.Item().PaddingTop(12).Text(term.Term).Bold().FontSize(12);
                        col.Item().PaddingTop(2).Table(t =>
                        {
                            t.ColumnsDefinition(c => { c.ConstantColumn(70); c.RelativeColumn(); c.ConstantColumn(55); c.ConstantColumn(55); });
                            void H(string x) => t.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text(x).Bold();
                            H("Code"); H("Course"); H("Credits"); H("Grade");
                            foreach (var cse in term.Courses)
                            {
                                t.Cell().Padding(4).Text(cse.Code);
                                t.Cell().Padding(4).Text(cse.Title);
                                t.Cell().Padding(4).Text(cse.Credits.ToString());
                                t.Cell().Padding(4).Text(cse.Grade ?? "-");
                            }
                        });
                        col.Item().PaddingTop(3).Text($"Term GPA {term.TermGpa:0.00}  ·  Cumulative GPA {term.CumulativeGpa:0.00}  ·  Credits {term.CumulativeCredits}  ·  Standing: {Humanise(term.Standing)}")
                            .FontSize(9).FontColor(Colors.Grey.Darken1);
                    }

                    col.Item().PaddingTop(16).LineHorizontal(1);
                    col.Item().PaddingTop(6).Text($"Cumulative GPA: {rec.Cgpa:0.00}   ·   Credits earned: {rec.CreditsEarned}/{rec.CreditsRequired}").Bold();
                    col.Item().Text($"Academic standing: {Humanise(rec.CurrentStanding)}" + (rec.Eligible ? "   ·   Eligible to graduate" : "")).Bold();
                });
                page.Footer().AlignCenter().Text($"Generated {DateTime.UtcNow:yyyy-MM-dd} · This is a system-generated transcript.")
                    .FontSize(8).FontColor(Colors.Grey.Medium);
            });
        }).GeneratePdf();
    }

    static string Humanise(string standing) => standing switch
    {
        "GoodStanding" => "Good Standing",
        "DeansList" => "Dean's List",
        _ => standing
    };

    public async Task<byte[]> CertificateAsync(int graduationApplicationId, CancellationToken ct = default)
    {
        var app = await _db.GraduationApplications.AsNoTracking()
            .Include(a => a.Student).ThenInclude(s => s.Programme)
            .Include(a => a.Convocation)
            .FirstOrDefaultAsync(a => a.Id == graduationApplicationId, ct)
            ?? throw new InvalidOperationException("Graduation application not found.");
        if (string.IsNullOrEmpty(app.CertificateNumber)) throw new InvalidOperationException("The award has not been approved yet.");

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(50);
                page.Content().Border(3).BorderColor("#1ABB9C").Padding(30).Column(col =>
                {
                    col.Item().AlignCenter().Text("University of the Commonwealth Caribbean").Bold().FontSize(22);
                    col.Item().AlignCenter().PaddingTop(4).Text("This is to certify that").FontSize(13).FontColor(Colors.Grey.Darken1);
                    col.Item().AlignCenter().PaddingTop(14).Text($"{app.Student.FirstName} {app.Student.LastName}").Bold().FontSize(28).FontColor("#2A3F54");
                    col.Item().AlignCenter().PaddingTop(14).Text("has satisfied all requirements and is hereby awarded the degree of").FontSize(13).FontColor(Colors.Grey.Darken1);
                    col.Item().AlignCenter().PaddingTop(10).Text(app.Student.Programme?.Name ?? "").Bold().FontSize(18);
                    col.Item().AlignCenter().PaddingTop(20).Text($"Conferred {(app.Convocation != null ? "at " + app.Convocation.Name + " on " + app.Convocation.Date.ToString("d MMMM yyyy") : app.DecidedUtc?.ToString("d MMMM yyyy"))}").FontSize(12);
                    col.Item().PaddingTop(30).Row(r =>
                    {
                        r.RelativeItem().AlignCenter().Column(c => { c.Item().LineHorizontal(1); c.Item().AlignCenter().Text("Registrar").FontSize(10); });
                        r.ConstantItem(60);
                        r.RelativeItem().AlignCenter().Column(c => { c.Item().LineHorizontal(1); c.Item().AlignCenter().Text("President").FontSize(10); });
                    });
                    col.Item().PaddingTop(16).AlignRight().Text($"Certificate No. {app.CertificateNumber}  ·  Student No. {app.Student.StudentNumber}  ·  CGPA {app.CgpaAtConferral:0.00}")
                        .FontSize(9).FontColor(Colors.Grey.Medium);
                });
            });
        }).GeneratePdf();
    }

    public async Task<byte[]> AcceptanceLetterAsync(int applicationId, CancellationToken ct = default)
    {
        var a = await _db.Applications.AsNoTracking().FirstOrDefaultAsync(x => x.Id == applicationId, ct)
                ?? throw new InvalidOperationException("Application not found.");
        var programme = await _db.Programmes.AsNoTracking().FirstOrDefaultAsync(p => p.Id == a.ProgrammeId, ct);
        var term = await _db.Terms.AsNoTracking().FirstOrDefaultAsync(t => t.Id == a.IntakeTermId, ct);
        string category = a.Decision == AdmissionCategory.None ? "admission" : Humanize(a.Decision.ToString());

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Margin(50);
                page.Header().Column(h =>
                {
                    h.Item().Text("University of the Commonwealth Caribbean").Bold().FontSize(16);
                    h.Item().Text("Office of Admissions").FontSize(10).FontColor(Colors.Grey.Darken1);
                });
                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(10);
                    col.Item().AlignRight().Text(DateTime.UtcNow.ToString("MMMM d, yyyy"));
                    col.Item().Text($"Dear {a.FirstName} {a.LastName},");
                    col.Item().Text($"Congratulations! On behalf of the University of the Commonwealth Caribbean, " +
                        $"it is my pleasure to offer you {category} to the {programme?.Name ?? "programme"} " +
                        $"commencing {term?.Name} {term?.Year}.");
                    col.Item().Text("Please complete and return the Placement Offer Response Form to confirm your acceptance, " +
                        "and submit any outstanding supporting documents within ten (10) business days of this letter.");
                    col.Item().Text($"Application reference: {a.ApplicationNumber}");
                    col.Item().PaddingTop(20).Text("Sincerely,");
                    col.Item().Text("Registrar");
                    col.Item().Text("University of the Commonwealth Caribbean");
                });
                page.Footer().AlignCenter().Text($"Generated {DateTime.UtcNow:yyyy-MM-dd} · Ref {a.ApplicationNumber}")
                    .FontSize(8).FontColor(Colors.Grey.Medium);
            });
        }).GeneratePdf();
    }

    static string Humanize(string pascal) =>
        string.Concat(pascal.Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + char.ToLower(ch) : char.ToString(char.ToLower(ch)))).Trim();
}
