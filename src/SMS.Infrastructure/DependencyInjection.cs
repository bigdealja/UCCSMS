using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SMS.Application.GradeImport;
using SMS.Application.Moodle;
using SMS.Infrastructure.GradeImport;
using SMS.Infrastructure.Moodle;
using SMS.Infrastructure.Exams;
using SMS.Application.Documents;
using SMS.Infrastructure.Documents;
using SMS.Application.Accounting;
using SMS.Infrastructure.Accounting;
using SMS.Infrastructure.Finance;
using SMS.Infrastructure.Grading;
using SMS.Application.Crm;
using SMS.Infrastructure.Crm;
using SMS.Infrastructure.Admissions;
using SMS.Infrastructure.Cases;
using SMS.Infrastructure.Notifications;
using SMS.Infrastructure.Assistant;
using SMS.Infrastructure.Pdf;
using SMS.Infrastructure.Security;
using SMS.Infrastructure.Audit;
using SMS.Infrastructure.Examiners;
using SMS.Infrastructure.QuestionPapers;
using SMS.Infrastructure.Scripts;
using SMS.Infrastructure.AssessmentOps;
using SMS.Infrastructure.Advisement;
using SMS.Infrastructure.StudentServices;
using SMS.Infrastructure.SchoolOps;
using SMS.Infrastructure.Registration;
using SMS.Infrastructure.Billing;
using SMS.Infrastructure.Curriculum;
using SMS.Infrastructure.Portal;
using SMS.Infrastructure.AcademicRecords;
using SMS.Infrastructure.Calendar;
using SMS.Infrastructure.Faculty;
using SMS.Infrastructure.Evaluations;
using SMS.Infrastructure.Graduation;
using SMS.Infrastructure.Reporting;
using SMS.Application.Messaging;
using SMS.Infrastructure.Messaging;
using SMS.Infrastructure.Thesis;
using SMS.Infrastructure.Identity;
using SMS.Application.Hr;
using SMS.Infrastructure.Hr;
using SMS.Application.Payments;
using SMS.Infrastructure.Payments;
using SMS.Application.Ai;
using SMS.Infrastructure.Ai;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.TryAddScoped<ICurrentUserAccessor, SystemCurrentUser>();
        services.AddScoped<IAuditLogger, AuditLogger>();

        // Connection string comes from env/secret file (SMS_DB), NEVER from source.
        var cs = config.GetConnectionString("Sms") ?? Environment.GetEnvironmentVariable("SMS_DB");
        if (!string.IsNullOrWhiteSpace(cs))
            services.AddDbContext<SmsDbContext>((sp, o) => o.UseSqlServer(cs).AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));
        else
            // Demo / no-DB mode: run entirely in memory (used for previews and local demos).
            services.AddDbContext<SmsDbContext>((sp, o) => o.UseInMemoryDatabase("sms-demo").AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>()));

        services.AddScoped<IGradeFileParser, SpreadsheetGradeFileParser>();
        services.AddScoped<GradeImportService>();

        // Moodle integration
        services.Configure<MoodleOptions>(config.GetSection("Moodle"));
        services.AddHttpClient<IMoodleClient, MoodleClient>();
        services.AddScoped<MoodleSyncService>();
        services.AddScoped<MoodleGradebookSyncService>();
        services.AddScoped<ExamService>();
        services.AddScoped<ExamSchedulingService>();
        services.AddScoped<ExamTimetableGenerator>();

        services.Configure<StorageOptions>(config.GetSection("Storage"));
        var provider = config.GetSection("Storage")["Provider"] ?? "FileSystem";
        if (string.Equals(provider, "S3", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IDocumentStorage, S3DocumentStorage>();
        else
            services.AddScoped<IDocumentStorage, FileSystemDocumentStorage>();
        services.AddScoped<DocumentService>();

        // Accounting integration is provider-agnostic: choose the implementation by config.
        // Add a new provider (QuickBooks, Xero, …) by implementing IAccountingProvider and
        // registering it here under its name — the finance module is untouched.
        services.Configure<AccountingOptions>(config.GetSection("Accounting"));
        var accProvider = config.GetSection("Accounting")["Provider"] ?? "None";
        if (string.Equals(accProvider, "Sage300", StringComparison.OrdinalIgnoreCase))
            services.AddHttpClient<IAccountingProvider, Sage300AccountingProvider>();
        else
            services.AddScoped<IAccountingProvider, NullAccountingProvider>();
        services.AddScoped<FinanceService>();
        services.AddScoped<GradingService>();
        services.AddScoped<GradeGovernanceService>();
        services.AddScoped<GradebookService>();

        // CRM is provider-agnostic: built-in, or an external CRM (Mautic, Salesforce, …) by config.
        services.Configure<CrmOptions>(config.GetSection("Crm"));
        var crmProvider = config.GetSection("Crm")["Provider"] ?? "BuiltIn";
        if (string.Equals(crmProvider, "Webhook", StringComparison.OrdinalIgnoreCase))
            services.AddHttpClient<ICrmProvider, WebhookCrmProvider>();
        else
            services.AddScoped<ICrmProvider, BuiltInCrmProvider>();
        services.AddScoped<AdmissionsService>();
        services.AddScoped<ApplicantPortalService>();

        // AI is pluggable and OFF by default (data-protection approval required to enable).
        services.Configure<AiOptions>(config.GetSection("Ai"));
        var aiProvider = config.GetSection("Ai")["Provider"] ?? "None";
        if (string.Equals(aiProvider, "OpenAiCompatible", StringComparison.OrdinalIgnoreCase))
            services.AddHttpClient<IAiAssistant, ChatCompletionAiAssistant>();
        else
            services.AddScoped<IAiAssistant, NullAiAssistant>();
        services.AddScoped<AdmissionsAiService>();
        services.AddScoped<CaseService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<AlertsService>();
        services.AddScoped<MetricsService>();
        services.AddScoped<AssistantService>();
        services.AddScoped<PdfService>();
        services.AddScoped<PermissionResolver>();
        services.AddScoped<ExaminerService>();
        services.AddScoped<QuestionPaperService>();
        services.AddScoped<ScriptCustodyService>();
        services.AddScoped<AssessmentOpsService>();
        services.AddScoped<AdvisementService>();
        services.AddScoped<StudentServicesService>();
        services.AddScoped<AttendanceService>();
        services.AddScoped<TimetableService>();
        services.AddScoped<NoticeService>();
        services.AddScoped<StaffService>();
        services.AddScoped<AcademicCalendarService>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<FacultyWorkloadService>();
        services.AddScoped<EvaluationService>();
        services.AddScoped<GraduationService>();
        services.AddScoped<ReportingService>();
        services.AddScoped<ThesisService>();
        services.Configure<IdentityOptions>(config.GetSection("Identity"));
        services.AddScoped<IdentifierService>();
        services.AddScoped<BillingService>();
        services.AddScoped<SMS.Infrastructure.Scholarships.ScholarshipService>();

        // Online payments are provider-agnostic (None | Sandbox | Hosted) — swap the gateway without
        // touching billing. Default None keeps online payments off until a gateway is configured.
        services.Configure<PaymentOptions>(config.GetSection("Payments"));
        var payProvider = config.GetSection("Payments")["Provider"] ?? "None";
        if (string.Equals(payProvider, "Hosted", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IPaymentProvider, HostedCheckoutPaymentProvider>();
        else if (string.Equals(payProvider, "Sandbox", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IPaymentProvider, SandboxPaymentProvider>();
        else
            services.AddScoped<IPaymentProvider, NullPaymentProvider>();
        services.AddScoped<PaymentService>();
        services.AddScoped<DegreeAuditService>();
        services.AddScoped<StudentPortalService>();
        services.AddScoped<AcademicRecordService>();

        // HR / payroll integration is provider-agnostic (None | Webhook).
        services.Configure<HrOptions>(config.GetSection("Hr"));
        var hrProvider = config.GetSection("Hr")["Provider"] ?? "None";
        if (string.Equals(hrProvider, "Webhook", StringComparison.OrdinalIgnoreCase))
            services.AddHttpClient<IHrProvider, WebhookHrProvider>();
        else
            services.AddScoped<IHrProvider, NullHrProvider>();
        services.AddScoped<PayrollService>();

        // Messaging (e-mail / SMS) is provider-agnostic and defaults to "None" (log-only, no external
        // send). Configure Notifications:Email:Provider = Smtp and Notifications:Sms:Provider = Webhook
        // to deliver through the institution's own mail server / SMS gateway. No vendor lock-in.
        services.Configure<MessagingOptions>(config.GetSection("Notifications"));
        var emailProvider = config.GetSection("Notifications:Email")["Provider"] ?? "None";
        if (string.Equals(emailProvider, "Smtp", StringComparison.OrdinalIgnoreCase))
            services.AddScoped<IEmailSender, SmtpEmailSender>();
        else
            services.AddScoped<IEmailSender, LoggingEmailSender>();
        var smsProvider = config.GetSection("Notifications:Sms")["Provider"] ?? "None";
        if (string.Equals(smsProvider, "Webhook", StringComparison.OrdinalIgnoreCase))
            services.AddHttpClient<ISmsSender, WebhookSmsSender>();
        else
            services.AddScoped<ISmsSender, LoggingSmsSender>();
        services.AddScoped<NotificationDispatcher>();
        return services;
    }
}
