using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;

namespace SMS.Infrastructure.Persistence;

/// <summary>Seeds a little demo data in Development so the UI isn't empty.
/// Idempotent: does nothing if students already exist.</summary>
public static class SeedData
{
    public static async Task EnsureSeededAsync(SmsDbContext db, CancellationToken ct = default)
    {
        if (db.Database.IsRelational()) await db.Database.MigrateAsync(ct);
        else await db.Database.EnsureCreatedAsync(ct);
        if (await db.Students.IgnoreQueryFilters().AnyAsync(ct)) return;

        var campus = new Campus { Code = "MAIN", Name = "Main Campus" };
        var school = new School { Code = "SCI", Name = "School of Science", Campus = campus };
        var prog = new Programme { Code = "BSC-CS", Name = "BSc Computer Science", School = school, CreditsRequired = 120 };
        var term = new Term { Name = "Fall", Year = 2026, Type = TermType.Semester, IsActive = true,
                              StartDate = new DateOnly(2026, 8, 25), EndDate = new DateOnly(2026, 12, 15) };
        var c1 = new Course { Code = "CS101", Title = "Intro to Programming", Credits = 3, Programme = prog };
        var c2 = new Course { Code = "CS102", Title = "Data Structures", Credits = 3, Programme = prog };
        db.AddRange(campus, school, prog, term, c1, c2);

        // Student numbers follow UCC's YYYYNNNN scheme (start year + running series). The first row keeps
        // a number "imported from Aeorion" (an earlier intake year) to show that migrated IDs are preserved;
        // the rest are current-intake numbers. E-mails use the institutional @stu.ucc.edu.jm domain.
        string[,] people = {
            {"20245429","Ada","Lovelace"}, {"20260001","Alan","Turing"}, {"20260002","Grace","Hopper"},
            {"20260003","Linus","Torvalds"}, {"20260004","Margaret","Hamilton"}
        };
        var students = new List<Student>();
        for (int i = 0; i < people.GetLength(0); i++)
        {
            var s = new Student {
                StudentNumber = people[i,0], FirstName = people[i,1], LastName = people[i,2],
                Email = $"{people[i,1].ToLower()}.{people[i,2].ToLower()}@stu.ucc.edu.jm", Status = StudentStatus.Active, Programme = prog };
            students.Add(s); db.Students.Add(s);
        }
        await db.SaveChangesAsync(ct);

        // Registrations + a couple of grades
        db.Enrollments.AddRange(
            new Enrollment { StudentId = students[0].Id, CourseId = c1.Id, TermId = term.Id, Status = EnrollmentStatus.Registered, LetterGrade = "A", FinalExamMark = 92 },
            new Enrollment { StudentId = students[1].Id, CourseId = c1.Id, TermId = term.Id, Status = EnrollmentStatus.Registered, LetterGrade = "B", FinalExamMark = 71 },
            new Enrollment { StudentId = students[0].Id, CourseId = c2.Id, TermId = term.Id, Status = EnrollmentStatus.Registered });

        // Admissions: a lead + two applications
        var lead = new Lead { FirstName = "Katherine", LastName = "Johnson", Email = "kjohnson@example.edu", Source = "Website", Status = LeadStatus.Qualified, ProgrammeOfInterestId = prog.Id };
        db.Leads.Add(lead);
        db.Applications.AddRange(
            new AdmissionApplication { ApplicationNumber = "APP-2026-A1B2C3", FirstName = "Katherine", LastName = "Johnson",
                Email = "kjohnson@example.edu", ProgrammeId = prog.Id, IntakeTermId = term.Id, Status = ApplicationStatus.UnderReview, AssignedOfficer = "officer.jane" },
            new AdmissionApplication { ApplicationNumber = "APP-2026-D4E5F6", FirstName = "Dorothy", LastName = "Vaughan",
                Email = "dvaughan@example.edu", ProgrammeId = prog.Id, IntakeTermId = term.Id, Status = ApplicationStatus.Accepted, Decision = AdmissionCategory.FullAcceptance, DecidedBy = "manager.bob" });

        // Exams + a room
        db.Rooms.AddRange(
            new Room { Code = "A101", Name = "Lecture Hall A", CampusId = campus.Id, Capacity = 120 },
            new Room { Code = "B201", Name = "Lecture Hall B", CampusId = campus.Id, Capacity = 60 },
            new Room { Code = "LAB1", Name = "Computer Lab 1", CampusId = campus.Id, Capacity = 30 });
        db.Exams.AddRange(
            new Exam { Title = "CS101 Final", CourseId = c1.Id, TermId = term.Id, ScheduledStart = new DateTimeOffset(2026,12,8,9,0,0,TimeSpan.Zero), DurationMinutes = 120, Room = "A101", Status = ExamStatus.Scheduled },
            new Exam { Title = "CS102 Final", CourseId = c2.Id, TermId = term.Id, ScheduledStart = new DateTimeOffset(2026,12,8,9,0,0,TimeSpan.Zero), DurationMinutes = 120, Room = "A101", Status = ExamStatus.Scheduled });

        // Finance: a fee type + a charge and a payment on student 1
        var fee = new FeeType { Code = "TUIT", Name = "Tuition", DefaultAmount = 150000m, DistributionCode = "4020-01-01" };
        db.FeeTypes.Add(fee);
        await db.SaveChangesAsync(ct);
        db.FinancialTransactions.AddRange(
            new FinancialTransaction { StudentId = students[0].Id, FeeTypeId = fee.Id, Type = TransactionType.Charge, Amount = 150000m, Description = "Tuition", PostedUtc = DateTimeOffset.UtcNow.AddDays(-20) },
            new FinancialTransaction { StudentId = students[0].Id, Type = TransactionType.Payment, Amount = -90000m, Method = PaymentMethod.Card, Reference = "RCPT-1001", Description = "Part payment", PostedUtc = DateTimeOffset.UtcNow.AddDays(-5) });

        // Teachers / staff
        // Teaching faculty use the @faculty.ucc.edu.jm domain (administrative staff would use @ucc.edu.jm).
        var t1 = new StaffFaculty { StaffNumber = "T001", FirstName = "Donald", LastName = "Knuth", Email = "donald.knuth@faculty.ucc.edu.jm", Department = "Computer Science", Title = "Professor", IsFaculty = true };
        var t2 = new StaffFaculty { StaffNumber = "T002", FirstName = "Barbara", LastName = "Liskov", Email = "barbara.liskov@faculty.ucc.edu.jm", Department = "Computer Science", Title = "Lecturer", IsFaculty = true };
        db.StaffFaculty.AddRange(t1, t2);

        // Notices
        db.Notices.AddRange(
            new Notice { Title = "Welcome to the Fall 2026 semester", Body = "Classes begin August 25. Check your timetable and settle any outstanding fees.", Audience = NoticeAudience.All, Pinned = true, PostedBy = "registrar" },
            new Notice { Title = "Exam timetable published", Body = "The end-of-semester examination timetable is now available under Examinations.", Audience = NoticeAudience.Students, PostedBy = "exams.officer" },
            new Notice { Title = "Staff meeting", Body = "Faculty meeting Friday 3pm in the Senate Room.", Audience = NoticeAudience.Staff, PostedBy = "dean" });
        await db.SaveChangesAsync(ct);

        // Notification delivery log (demo) — no external provider configured, so these are "Logged".
        db.NotificationOutbox.AddRange(
            new NotificationOutbox { Channel = DeliveryChannel.Email, To = "grace.hopper@stu.ucc.edu.jm", Subject = "Outstanding balance reminder", Body = "Your account has an outstanding balance. Please settle before registration.", Status = DeliveryStatus.Logged, Provider = "None", SentUtc = DateTimeOffset.UtcNow.AddHours(-26) },
            new NotificationOutbox { Channel = DeliveryChannel.Sms, To = "+1 876 555 0142", Body = "UCC: Exam timetable is now published. Check your student portal.", Status = DeliveryStatus.Logged, Provider = "None", SentUtc = DateTimeOffset.UtcNow.AddHours(-3) });
        await db.SaveChangesAsync(ct);

        // Timetable (CS101 Mon/Wed, CS102 Tue/Thu)
        db.TimetableSlots.AddRange(
            new TimetableSlot { CourseId = c1.Id, TermId = term.Id, Day = DayOfWeek.Monday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Room = "A101", StaffFacultyId = t1.Id },
            new TimetableSlot { CourseId = c1.Id, TermId = term.Id, Day = DayOfWeek.Wednesday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30), Room = "A101", StaffFacultyId = t1.Id },
            new TimetableSlot { CourseId = c2.Id, TermId = term.Id, Day = DayOfWeek.Tuesday, StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(12, 30), Room = "B201", StaffFacultyId = t2.Id },
            new TimetableSlot { CourseId = c2.Id, TermId = term.Id, Day = DayOfWeek.Thursday, StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(12, 30), Room = "B201", StaffFacultyId = t2.Id });

        // Attendance: a week of CS101 for the first three students
        var start = new DateOnly(2026, 9, 1);
        for (int d = 0; d < 5; d++)
        {
            var day = start.AddDays(d);
            for (int si = 0; si < 3; si++)
            {
                var status = (si + d) % 4 == 3 ? AttendanceStatus.Absent : (si + d) % 5 == 4 ? AttendanceStatus.Late : AttendanceStatus.Present;
                db.AttendanceRecords.Add(new AttendanceRecord { StudentId = students[si].Id, CourseId = c1.Id, TermId = term.Id, Date = day, Status = status });
            }
        }

        // Registration: sections, a prerequisite (CS102 needs CS101), and a financial hold
        var sec101 = new CourseSection { CourseId = c1.Id, TermId = term.Id, SectionCode = "01", Capacity = 30, StaffFacultyId = t1.Id };
        var sec102 = new CourseSection { CourseId = c2.Id, TermId = term.Id, SectionCode = "01", Capacity = 2, StaffFacultyId = t2.Id };
        db.CourseSections.AddRange(sec101, sec102);
        db.CoursePrerequisites.Add(new CoursePrerequisite { CourseId = c2.Id, RequiresCourseId = c1.Id });
        // Grace (student 3) has an outstanding-fees hold -> registration is blocked until released
        db.RegistrationHolds.Add(new RegistrationHold { StudentId = students[2].Id, Type = HoldType.Financial, Reason = "Outstanding tuition balance", PlacedBy = "finance.office" });
        await db.SaveChangesAsync(ct);

        // Link the existing CS101 enrolments to its section and mark them Completed (so CS101 can
        // satisfy the CS102 prerequisite); put the CS102 enrolment on its section as Registered.
        foreach (var e in await db.Enrollments.Where(e => e.CourseId == c1.Id && e.TermId == term.Id).ToListAsync(ct))
        { e.CourseSectionId = sec101.Id; e.Status = EnrollmentStatus.Completed; }
        foreach (var e in await db.Enrollments.Where(e => e.CourseId == c2.Id && e.TermId == term.Id).ToListAsync(ct))
        { e.CourseSectionId = sec102.Id; e.Status = EnrollmentStatus.Registered; }

        // A currently-registered (ungraded) cohort so both finals have candidates to seat, with Grace
        // registered in BOTH courses — the automatic timetable generator must place the two exams in
        // different sittings to avoid her clash (and the seeded same-time exams make the clash check show it).
        db.Enrollments.AddRange(
            new Enrollment { StudentId = students[2].Id, CourseId = c1.Id, TermId = term.Id, CourseSectionId = sec101.Id, Status = EnrollmentStatus.Registered },
            new Enrollment { StudentId = students[3].Id, CourseId = c1.Id, TermId = term.Id, CourseSectionId = sec101.Id, Status = EnrollmentStatus.Registered },
            new Enrollment { StudentId = students[2].Id, CourseId = c2.Id, TermId = term.Id, CourseSectionId = sec102.Id, Status = EnrollmentStatus.Registered });

        // Billing: an issued, overdue invoice for Linus (triggers an AUTO financial hold), a
        // scholarship credit for Alan, and an instalment plan for Linus.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var inv = new Invoice
        {
            Number = "INV-2026-000001", StudentId = students[3].Id, TermId = term.Id,
            DueDate = today.AddDays(-7), IssuedUtc = DateTimeOffset.UtcNow.AddDays(-30), Status = InvoiceStatus.Issued,
            Lines = { new InvoiceLine { Description = "Tuition", Amount = 150000m, FeeTypeId = fee.Id },
                      new InvoiceLine { Description = "Lab fee", Amount = 5000m } }
        };
        db.Invoices.Add(inv);
        db.FinancialTransactions.Add(new FinancialTransaction { StudentId = students[3].Id, FeeTypeId = fee.Id, Type = TransactionType.Charge, Amount = 155000m, Description = "Invoice INV-2026-000001", PostedUtc = DateTimeOffset.UtcNow.AddDays(-30) });
        db.RegistrationHolds.Add(new RegistrationHold { StudentId = students[3].Id, Type = HoldType.Financial, Reason = "AUTO: overdue student account", PlacedBy = "billing.system" });

        db.ScholarshipAwards.Add(new ScholarshipAward { StudentId = students[1].Id, Name = "Dean's Merit Award", Sponsor = "UCC Foundation", Amount = 50000m, TermId = term.Id, AppliedUtc = DateTimeOffset.UtcNow });
        db.FinancialTransactions.Add(new FinancialTransaction { StudentId = students[1].Id, Type = TransactionType.Payment, Amount = -50000m, Method = PaymentMethod.Scholarship, Reference = "Dean's Merit Award", Description = "Scholarship/aid: Dean's Merit Award", PostedUtc = DateTimeOffset.UtcNow });

        db.PaymentPlans.Add(new PaymentPlan
        {
            StudentId = students[3].Id, TermId = term.Id, TotalAmount = 60000m, Status = PlanStatus.Active,
            Installments = { new Installment { Seq = 1, DueDate = today.AddDays(-1), Amount = 20000m },
                             new Installment { Seq = 2, DueDate = today.AddDays(29), Amount = 20000m },
                             new Installment { Seq = 3, DueDate = today.AddDays(59), Amount = 20000m } }
        });

        // Curriculum: a Core requirement group (both CS courses) for the BSc programme.
        db.ProgramRequirements.Add(new ProgramRequirement
        {
            ProgrammeId = prog.Id, Name = "Core Courses", Kind = RequirementKind.AllOf, CreditsRequired = 6,
            Courses = { new RequirementCourse { CourseId = c1.Id }, new RequirementCourse { CourseId = c2.Id } }
        });

        // Academic calendar for the active term. Deadlines are set relative to "now" so the demo's
        // registration stays open while still exercising the add/drop and withdrawal windows.
        var now = DateOnly.FromDateTime(DateTime.UtcNow);
        db.AcademicCalendarEvents.AddRange(
            new AcademicCalendarEvent { TermId = term.Id, Name = "Semester begins", Type = CalendarEventType.TermStart, StartDate = term.StartDate },
            new AcademicCalendarEvent { TermId = term.Id, Name = "Add/drop deadline", Type = CalendarEventType.AddDropDeadline, StartDate = now.AddDays(14) },
            new AcademicCalendarEvent { TermId = term.Id, Name = "Course withdrawal deadline", Type = CalendarEventType.WithdrawalDeadline, StartDate = now.AddDays(45) },
            new AcademicCalendarEvent { TermId = term.Id, Name = "Examination period", Type = CalendarEventType.ExamStart, StartDate = now.AddDays(50), EndDate = now.AddDays(60) },
            new AcademicCalendarEvent { TermId = term.Id, Name = "Public holiday", Type = CalendarEventType.Holiday, StartDate = now.AddDays(20) },
            new AcademicCalendarEvent { TermId = term.Id, Name = "Semester ends", Type = CalendarEventType.TermEnd, StartDate = term.EndDate });

        // Course/instructor evaluation question set.
        var qClear = new EvaluationQuestion { Text = "The instructor explained concepts clearly", Type = EvalQuestionType.Rating, SortOrder = 1 };
        var qOrg = new EvaluationQuestion { Text = "The course was well organised", Type = EvalQuestionType.Rating, SortOrder = 2 };
        var qFair = new EvaluationQuestion { Text = "Assessments were fair", Type = EvalQuestionType.Rating, SortOrder = 3 };
        var qText = new EvaluationQuestion { Text = "What could be improved?", Type = EvalQuestionType.Text, SortOrder = 4 };
        db.EvaluationQuestions.AddRange(qClear, qOrg, qFair, qText);
        await db.SaveChangesAsync(ct);

        // A couple of anonymous responses for the CS102 section so results aren't empty.
        db.EvaluationResponses.Add(new EvaluationResponse { CourseSectionId = sec102.Id, Answers =
        {
            new EvaluationAnswer { EvaluationQuestionId = qClear.Id, Rating = 5 },
            new EvaluationAnswer { EvaluationQuestionId = qOrg.Id, Rating = 4 },
            new EvaluationAnswer { EvaluationQuestionId = qFair.Id, Rating = 5 },
            new EvaluationAnswer { EvaluationQuestionId = qText.Id, Text = "More worked examples in class." },
        }});
        db.EvaluationResponses.Add(new EvaluationResponse { CourseSectionId = sec102.Id, Answers =
        {
            new EvaluationAnswer { EvaluationQuestionId = qClear.Id, Rating = 4 },
            new EvaluationAnswer { EvaluationQuestionId = qOrg.Id, Rating = 4 },
            new EvaluationAnswer { EvaluationQuestionId = qFair.Id, Rating = 3 },
            new EvaluationAnswer { EvaluationQuestionId = qText.Id, Text = "Fairer weighting on the final." },
        }});
        db.EvaluationCompletions.AddRange(
            new EvaluationCompletion { CourseSectionId = sec102.Id, StudentId = students[0].Id },
            new EvaluationCompletion { CourseSectionId = sec102.Id, StudentId = students[1].Id });

        // Graduation: Margaret (student 5) completed both courses and applies to graduate; a Fall
        // convocation is scheduled. (Her credits fall short of the 120 total, so clearance flags that
        // — the registrar can override to confer in the demo.)
        db.Enrollments.AddRange(
            new Enrollment { StudentId = students[4].Id, CourseId = c1.Id, TermId = term.Id, Status = EnrollmentStatus.Completed, LetterGrade = "A", FinalExamMark = 88 },
            new Enrollment { StudentId = students[4].Id, CourseId = c2.Id, TermId = term.Id, Status = EnrollmentStatus.Completed, LetterGrade = "B", FinalExamMark = 78 });
        db.GraduationApplications.Add(new GraduationApplication { StudentId = students[4].Id, TermId = term.Id, Status = GraduationStatus.Applied });
        db.Convocations.Add(new Convocation { Name = "Fall 2026 Convocation", Date = now.AddDays(70), Venue = "National Arena" });

        // Graduate studies: a master's thesis for Ada (student 1), co-supervised, mid-flight with a
        // completed proposal, an overdue draft and an upcoming defense.
        db.ThesisProjects.Add(new ThesisProject
        {
            StudentId = students[0].Id, Level = ThesisLevel.Masters, Status = ThesisStatus.InProgress,
            Title = "Formal Verification of Concurrent Scheduling Algorithms",
            ResearchArea = "Programming Languages & Formal Methods",
            Abstract = "An investigation into mechanised proofs of correctness for work-stealing schedulers.",
            StartDate = now.AddDays(-300), TargetCompletionDate = now.AddDays(120),
            Supervisions =
            {
                new ThesisSupervision { SupervisorId = t1.Id, Role = SupervisionRole.Primary },
                new ThesisSupervision { SupervisorId = t2.Id, Role = SupervisionRole.CoSupervisor },
            },
            Milestones =
            {
                new ThesisMilestone { Name = "Proposal defense", DueDate = now.AddDays(-240), CompletedDate = now.AddDays(-238), Status = MilestoneStatus.Completed },
                new ThesisMilestone { Name = "Literature review", DueDate = now.AddDays(-150), CompletedDate = now.AddDays(-140), Status = MilestoneStatus.Completed },
                new ThesisMilestone { Name = "First full draft", DueDate = now.AddDays(-10), Status = MilestoneStatus.Pending },
                new ThesisMilestone { Name = "Thesis submission", DueDate = now.AddDays(90), Status = MilestoneStatus.Pending },
            },
            Defenses =
            {
                new ThesisDefense { ScheduledUtc = DateTimeOffset.UtcNow.AddDays(100), Venue = "Senate Room", Panel = "Prof. D. Knuth (chair), Dr. B. Liskov, external examiner TBC", Outcome = DefenseOutcome.Scheduled },
            },
        });

        await db.SaveChangesAsync(ct);
    }
}
