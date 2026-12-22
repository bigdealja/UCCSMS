using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Identity;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class IdentifierServiceTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new SmsDbContext(opts);
    }
    static IdentifierService Svc(SmsDbContext db) => new(db, Options.Create(new IdentityOptions()));
    static Programme Prog(SmsDbContext db) { var p = new Programme { Code = "P", Name = "P" }; db.Programmes.Add(p); db.SaveChanges(); return p; }

    [Fact]
    public async Task First_number_of_a_year_is_year_plus_0001()
    {
        using var db = NewDb();
        Assert.Equal("20260001", await Svc(db).NextStudentNumberAsync(2026));
    }

    [Fact]
    public async Task Number_continues_the_series_after_the_highest_for_that_year()
    {
        using var db = NewDb();
        var prog = Prog(db);
        db.Students.AddRange(
            new Student { StudentNumber = "20260001", FirstName = "A", LastName = "A", ProgrammeId = prog.Id },
            new Student { StudentNumber = "20260007", FirstName = "B", LastName = "B", ProgrammeId = prog.Id },  // gaps are fine
            new Student { StudentNumber = "20250009", FirstName = "C", LastName = "C", ProgrammeId = prog.Id }); // other year ignored
        await db.SaveChangesAsync();
        Assert.Equal("20260008", await Svc(db).NextStudentNumberAsync(2026));
        Assert.Equal("20250010", await Svc(db).NextStudentNumberAsync(2025));
        Assert.Equal("20270001", await Svc(db).NextStudentNumberAsync(2027));
    }

    [Fact]
    public async Task Imported_number_is_respected_so_generation_never_collides_with_it()
    {
        using var db = NewDb();
        var prog = Prog(db);
        // an imported Aeorion number for 2024
        db.Students.Add(new Student { StudentNumber = "20245429", FirstName = "Ada", LastName = "Lovelace", ProgrammeId = prog.Id });
        await db.SaveChangesAsync();
        Assert.Equal("20245430", await Svc(db).NextStudentNumberAsync(2024));
    }

    [Theory]
    [InlineData(IdentityPopulation.Student, "@stu.ucc.edu.jm")]
    [InlineData(IdentityPopulation.Faculty, "@faculty.ucc.edu.jm")]
    [InlineData(IdentityPopulation.Staff, "@ucc.edu.jm")]
    public async Task Email_uses_the_right_domain_for_the_population(IdentityPopulation pop, string domain)
    {
        using var db = NewDb();
        var email = await Svc(db).GenerateEmailAsync("Jane", "Smith", pop);
        Assert.Equal($"jane.smith{domain}", email);
    }

    [Fact]
    public async Task Email_sanitises_names_and_suffixes_on_collision_across_students_and_staff()
    {
        using var db = NewDb();
        var prog = Prog(db);
        var svc = Svc(db);
        // existing student already holds the base address
        db.Students.Add(new Student { StudentNumber = "20260001", FirstName = "Jane", LastName = "Smith", Email = "jane.smith@stu.ucc.edu.jm", ProgrammeId = prog.Id });
        // and a staff member holds the first suffix on the same domain
        db.StaffFaculty.Add(new StaffFaculty { StaffNumber = "T1", FirstName = "Jane", LastName = "Smith", Email = "jane.smith2@stu.ucc.edu.jm" });
        await db.SaveChangesAsync();

        var email = await svc.GenerateEmailAsync("Jane", "Smith", IdentityPopulation.Student);
        Assert.Equal("jane.smith3@stu.ucc.edu.jm", email);

        // punctuation/spacing is stripped: "O'Brien-Clarke" -> "obrienclarke"
        var clean = await svc.GenerateEmailAsync("Mary-Ann", "O'Brien Clarke", IdentityPopulation.Faculty);
        Assert.Equal("maryann.obrienclarke@faculty.ucc.edu.jm", clean);
    }
}
