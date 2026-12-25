namespace SMS.Infrastructure.Security;

/// <summary>The permission catalogue and the default role → permission map (configurable in the DB
/// afterwards).</summary>
public static class Permissions
{
    public static readonly (string Key, string Desc)[] All =
    {
        ("students.read", "View students"), ("students.write", "Create/edit students"),
        ("admissions.read", "View admissions"), ("admissions.decide", "Record admission decisions"),
        ("registration.read", "View registration/sections"),
        ("registration.write", "Register/add-drop"),
        ("registration.manage", "Manage sections, prerequisites & holds"),
        ("grades.read", "View grades"), ("grades.import", "Import grades"),
        ("grades.change.propose", "Propose a grade change"), ("grades.change.approve", "Approve a grade change"),
        ("exams.manage", "Manage exams"), ("exams.schedule", "Schedule exams/rooms"),
        ("finance.read", "View finance"), ("finance.post", "Post charges/payments"),
        ("billing.read", "View student accounts"), ("billing.manage", "Invoices, plans, scholarships, late fees"),
        ("curriculum.read", "View curriculum/degree audit"), ("curriculum.manage", "Manage programme requirements"),
        ("documents.read", "View documents"), ("documents.write", "Upload documents"),
        ("cases.read", "View cases"), ("cases.create", "Raise cases"), ("cases.approve", "Approve cases"),
        ("reports.read", "View reports/KPIs"), ("assistant.use", "Use the assistant"),
        ("portal.use", "Use the student self-service portal"),
        ("transcripts.read", "View transcripts & academic standing"),
        ("calendar.read", "View the academic calendar"), ("calendar.manage", "Manage the academic calendar"),
        ("pdf.generate", "Generate PDFs"), ("admin.manage", "Manage roles & users"),
        ("audit.read", "View the audit log"),
        ("examiners.manage", "Manage external examiners"),
        ("papers.manage", "Manage question papers"),
        ("scripts.manage", "Manage script custody"),
        ("payroll.manage", "Manage exam-work pay claims"),
        ("studentservices.read", "View housing/sports/chapel"),
        ("studentservices.manage", "Manage housing/sports/chapel"),
        ("health.manage", "Manage confidential health records"),
        ("attendance.read", "View attendance"),
        ("attendance.manage", "Record attendance"),
        ("timetable.read", "View timetable"),
        ("timetable.manage", "Manage timetable"),
        ("notices.read", "View notices"),
        ("notices.manage", "Post notices"),
        ("staff.read", "View teachers/staff"),
        ("workload.read", "View faculty workload"), ("workload.manage", "Assign instructors to sections"),
        ("evaluations.read", "View evaluation results"), ("evaluations.manage", "Manage evaluation questions"), ("evaluations.submit", "Submit a course evaluation"),
        ("graduation.read", "View graduation applications"), ("graduation.manage", "Clear, approve & confer graduation"), ("graduation.apply", "Apply to graduate"),
        ("notifications.read", "View the notification delivery log"), ("notifications.send", "Send e-mail/SMS & broadcast notices"),
        ("thesis.read", "View theses & supervision"), ("thesis.manage", "Manage theses, milestones & defenses"), ("thesis.supervise", "Record supervision progress on own theses"),
        ("staff.manage", "Manage teachers/staff"),
        ("migration.run", "Run legacy (Aeorion) data migration"),
        ("scholarships.read", "View scholarship schemes & applications"),
        ("scholarships.manage", "Create schemes & decide scholarship applications"),
        ("scholarships.apply", "Apply for a scholarship / financial aid"),
    };

    public static readonly Dictionary<string, string[]> RoleMap = new()
    {
        ["Admin"] = All.Select(p => p.Key).ToArray(),
        ["Registrar"] = new[] { "students.read","students.write","admissions.read","admissions.decide","registration.read","registration.write","registration.manage","billing.read","curriculum.read","curriculum.manage","transcripts.read","calendar.read","calendar.manage",
            "grades.read","grades.change.approve","documents.read","documents.write","cases.read","cases.create","cases.approve",
            "reports.read","pdf.generate","exams.manage","audit.read","examiners.manage","papers.manage","scripts.manage","payroll.manage","studentservices.read","studentservices.manage","attendance.read","attendance.manage","timetable.read","timetable.manage","notices.read","notices.manage","staff.read","staff.manage","workload.read","workload.manage","evaluations.read","evaluations.manage","graduation.read","graduation.manage","notifications.read","notifications.send","thesis.read","thesis.manage","migration.run","scholarships.read","scholarships.manage" },
        ["AdmissionsOfficer"] = new[] { "admissions.read","admissions.decide","students.read","documents.read","documents.write","cases.read","cases.create","pdf.generate" },
        ["ExaminationOfficer"] = new[] { "exams.manage","exams.schedule","grades.read","grades.change.propose","cases.read","cases.create","reports.read","pdf.generate","examiners.manage","papers.manage","scripts.manage" },
        ["Lecturer"] = new[] { "grades.read","grades.import","grades.change.propose","cases.read","cases.create","assistant.use","attendance.read","attendance.manage","timetable.read","notices.read","students.read","staff.read","thesis.read","thesis.supervise" },
        ["Dean"] = new[] { "grades.change.approve","cases.approve","reports.read","students.read","examiners.manage","curriculum.read","curriculum.manage","transcripts.read","calendar.read","calendar.manage","workload.read","workload.manage","evaluations.read","evaluations.manage","graduation.read","graduation.manage","notifications.read","thesis.read","thesis.manage" },
        ["FinanceOfficer"] = new[] { "finance.read","finance.post","students.read","reports.read","payroll.manage","billing.read","billing.manage","scholarships.read","scholarships.manage" },
        ["Student"] = new[] { "assistant.use","notices.read","timetable.read","attendance.read","registration.read","registration.write","billing.read","curriculum.read","portal.use","transcripts.read","calendar.read","evaluations.submit","graduation.apply","graduation.read","thesis.read","scholarships.read","scholarships.apply" },
        ["Teacher"] = new[] { "students.read","grades.read","grades.import","grades.change.propose","attendance.read","attendance.manage","timetable.read","notices.read","cases.read","cases.create","assistant.use","staff.read","registration.read","calendar.read","workload.read","evaluations.read","thesis.read","thesis.supervise" },
        ["Auditor"] = new[] { "students.read","admissions.read","grades.read","finance.read","documents.read","cases.read","reports.read","audit.read","transcripts.read","calendar.read","graduation.read","notifications.read","thesis.read" },
    };
}
