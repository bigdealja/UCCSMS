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

    const string Ink = "#2A3F54", Teal = "#1ABB9C";

    /// <summary>A printable student ID card (CR80 / credit-card size) with an initials photo panel and a
    /// scannable Code 39 barcode of the student number — for gate access, library and exam check-in.</summary>
    public async Task<byte[]> StudentIdCardAsync(int studentId, CancellationToken ct = default)
    {
        var s = await _db.Students.AsNoTracking()
            .Include(x => x.Programme).ThenInclude(p => p.School).ThenInclude(sc => sc.Campus)
            .FirstOrDefaultAsync(x => x.Id == studentId, ct)
            ?? throw new InvalidOperationException("Student not found.");

        var initials = string.Concat(new[] { s.FirstName, s.LastName }
            .Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => char.ToUpperInvariant(n.Trim()[0])));
        var issued = DateTime.UtcNow;
        var expires = new DateOnly(issued.Year + 1, 8, 31);   // end of the next academic year
        var modules = Code39(s.StudentNumber, 1.05f, 2.5f);

        // CR80: 85.6mm x 54mm -> points (1mm = 2.83465pt).
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(new PageSize(242.6f, 153.1f));
                page.Margin(0);
                page.Content().Border(1).BorderColor(Teal).Column(col =>
                {
                    // Header band
                    col.Item().Background(Ink).Padding(6).Row(r =>
                    {
                        r.RelativeItem().Column(h =>
                        {
                            h.Item().Text("UNIVERSITY OF THE").FontColor(Colors.White).Bold().FontSize(8);
                            h.Item().Text("COMMONWEALTH CARIBBEAN").FontColor(Colors.White).Bold().FontSize(8);
                        });
                        r.ConstantItem(70).AlignRight().AlignMiddle().Text("STUDENT ID").FontColor(Teal).Bold().FontSize(8);
                    });

                    // Body: photo panel + details
                    col.Item().PaddingHorizontal(8).PaddingTop(6).Row(r =>
                    {
                        r.ConstantItem(52).Column(p =>
                        {
                            p.Item().Height(50).Background(Teal).AlignCenter().AlignMiddle()
                                .Text(initials.Length == 0 ? "?" : initials).FontColor(Colors.White).Bold().FontSize(22);
                            p.Item().PaddingTop(2).AlignCenter().Text(Humanise2(s.Status.ToString())).FontSize(6).FontColor(Colors.Grey.Darken1);
                        });
                        r.ConstantItem(8);
                        r.RelativeItem().Column(d =>
                        {
                            d.Item().Text($"{s.FirstName} {s.LastName}").Bold().FontSize(12).FontColor(Ink);
                            d.Item().PaddingTop(2).Text(t => { t.Span("ID  ").FontSize(7).FontColor(Colors.Grey.Darken1); t.Span(s.StudentNumber).Bold().FontSize(9); });
                            d.Item().Text(s.Programme?.Name ?? "").FontSize(7.5f).FontColor(Ink);
                            d.Item().Text($"{s.Programme?.Level}  ·  {s.Programme?.School?.Campus?.Name ?? "UCC"}").FontSize(7).FontColor(Colors.Grey.Darken1);
                            d.Item().PaddingTop(3).Text($"Issued {issued:MMM yyyy}   ·   Valid thru {expires:MMM yyyy}").FontSize(6.5f).FontColor(Colors.Grey.Darken1);
                        });
                    });

                    // Barcode
                    col.Item().PaddingHorizontal(8).PaddingTop(4).Height(22).Row(r =>
                    {
                        foreach (var (bar, w) in modules) r.ConstantItem(w).Background(bar ? "#000000" : Colors.White);
                    });
                    col.Item().PaddingBottom(3).AlignCenter().Text(s.StudentNumber).FontSize(7).LetterSpacing(0.08f).FontColor(Ink);
                });
            });
        }).GeneratePdf();
    }

    static string Humanise2(string s) => string.Concat(s.Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + ch : ch.ToString()));

    // ---- Code 39 (no dependency): encodes [0-9 A-Z - . space], wrapped in the '*' start/stop guard. ----
    static readonly Dictionary<char, string> C39 = new()
    {
        ['0']="nnnwwnwnn",['1']="wnnwnnnnw",['2']="nnwwnnnnw",['3']="wnwwnnnnn",['4']="nnnwwnnnw",
        ['5']="wnnwwnnnn",['6']="nnwwwnnnn",['7']="nnnwnnwnw",['8']="wnnwnnwnn",['9']="nnwwnnwnn",
        ['A']="wnnnnwnnw",['B']="nnwnnwnnw",['C']="wnwnnwnnn",['D']="nnnnwwnnw",['E']="wnnnwwnnn",
        ['F']="nnwnwwnnn",['G']="nnnnnwwnw",['H']="wnnnnwwnn",['I']="nnwnnwwnn",['J']="nnnnwwwnn",
        ['K']="wnnnnnnww",['L']="nnwnnnnww",['M']="wnwnnnnwn",['N']="nnnnwnnww",['O']="wnnnwnnwn",
        ['P']="nnwnwnnwn",['Q']="nnnnnnwww",['R']="wnnnnnwwn",['S']="nnwnnnwwn",['T']="nnnnwnwwn",
        ['U']="wwnnnnnnw",['V']="nwwnnnnnw",['W']="wwwnnnnnn",['X']="nwnnwnnnw",['Y']="wwnnwnnnn",
        ['Z']="nwwnwnnnn",['-']="nwnnnnwnw",['.']="wwnnnnwnn",[' ']="nwwnnnwnn",['*']="nwnnwnwnn",
    };

    static List<(bool bar, float w)> Code39(string text, float narrow, float wide)
    {
        var mods = new List<(bool, float)>();
        var data = "*" + new string((text ?? "").ToUpperInvariant().Where(c => C39.ContainsKey(c) && c != '*').ToArray()) + "*";
        for (int i = 0; i < data.Length; i++)
        {
            var pat = C39[data[i]];
            for (int e = 0; e < 9; e++) mods.Add((e % 2 == 0, pat[e] == 'w' ? wide : narrow));
            if (i < data.Length - 1) mods.Add((false, narrow));   // inter-character gap
        }
        return mods;
    }
}
