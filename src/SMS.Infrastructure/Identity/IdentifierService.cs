using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Identity;

/// <summary>Generates institutional identifiers so they are never keyed by hand (eliminating typos and
/// duplicates): student numbers (YYYYNNNN — start year + a continuing per-year series) and role-based
/// e-mail addresses. Numbers imported from the legacy Aeorion system are always kept as-is; generation
/// only fills a blank, and new numbers continue the series after the highest existing one for that year.</summary>
public class IdentifierService
{
    private readonly SmsDbContext _db;
    private readonly IdentityOptions _opt;
    public IdentifierService(SmsDbContext db, IOptions<IdentityOptions> opt) { _db = db; _opt = opt.Value; }

    /// <summary>Next free student number for an intake year, e.g. 2026 -> "20260001", continuing after the
    /// highest number already issued for that year (imported Aeorion numbers included).</summary>
    public async Task<string> NextStudentNumberAsync(int startYear, CancellationToken ct = default)
    {
        var prefix = startYear.ToString("D4");
        // Include soft-deleted so a retired number is never reissued.
        var existing = await _db.Students.IgnoreQueryFilters()
            .Where(s => s.StudentNumber.StartsWith(prefix))
            .Select(s => s.StudentNumber).ToListAsync(ct);

        int max = 0;
        foreach (var n in existing)
            if (n.Length > prefix.Length && int.TryParse(n[prefix.Length..], out var seq) && seq > max)
                max = seq;

        return prefix + (max + 1).ToString("D" + _opt.StudentNumberSequenceWidth);
    }

    public string DomainFor(IdentityPopulation p) => p switch
    {
        IdentityPopulation.Student => _opt.StudentEmailDomain,
        IdentityPopulation.Faculty => _opt.FacultyEmailDomain,
        _ => _opt.StaffEmailDomain,
    };

    /// <summary>A unique, sanitised firstname.lastname@domain address, suffixing a number on collision
    /// (across both students and staff), e.g. jane.smith@stu.ucc.edu.jm, then jane.smith2@...</summary>
    public async Task<string> GenerateEmailAsync(string firstName, string lastName, IdentityPopulation population, CancellationToken ct = default)
    {
        var local = $"{Clean(firstName)}.{Clean(lastName)}".Trim('.');
        if (local.Length == 0) local = "user";
        var domain = DomainFor(population);

        // Pull existing addresses on this domain once, compare case-insensitively.
        var atDomain = "@" + domain;
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        taken.UnionWith(await _db.Students.IgnoreQueryFilters().Where(s => s.Email != null && s.Email.EndsWith(atDomain)).Select(s => s.Email!).ToListAsync(ct));
        taken.UnionWith(await _db.StaffFaculty.IgnoreQueryFilters().Where(s => s.Email != null && s.Email.EndsWith(atDomain)).Select(s => s.Email!).ToListAsync(ct));

        var candidate = $"{local}{atDomain}";
        int n = 1;
        while (taken.Contains(candidate)) { n++; candidate = $"{local}{n}{atDomain}"; }
        return candidate;
    }

    static string Clean(string s) => new(((s ?? "").ToLowerInvariant()).Where(char.IsLetterOrDigit).ToArray());
}
