using Microsoft.EntityFrameworkCore;
using SMS.Application.Messaging;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Messaging;
using SMS.Infrastructure.Persistence;
using Xunit;

namespace SMS.Tests;

public class MessagingTests
{
    static SmsDbContext NewDb()
    {
        var opts = new DbContextOptionsBuilder<SmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        return new SmsDbContext(opts);
    }

    // A stand-in "external" sender so we can assert Sent vs Logged status.
    class FakeEmail : IEmailSender
    {
        private readonly bool _ok;
        public List<EmailMessage> Sent { get; } = new();
        public FakeEmail(bool ok) => _ok = ok;
        public string Name => "Fake";
        public bool IsExternal => true;
        public Task<DeliveryResult> SendAsync(EmailMessage m, CancellationToken ct = default)
        { Sent.Add(m); return Task.FromResult(_ok ? DeliveryResult.Ok("fake") : DeliveryResult.Fail("boom")); }
    }
    class FakeSms : ISmsSender
    {
        public string Name => "Fake";
        public bool IsExternal => true;
        public Task<DeliveryResult> SendAsync(SmsMessage m, CancellationToken ct = default) => Task.FromResult(DeliveryResult.Ok("fake"));
    }

    [Fact]
    public async Task Default_providers_log_only_and_record_outbox()
    {
        using var db = NewDb();
        var disp = new NotificationDispatcher(db,
            new LoggingEmailSender(new Microsoft.Extensions.Logging.Abstractions.NullLogger<LoggingEmailSender>()),
            new LoggingSmsSender(new Microsoft.Extensions.Logging.Abstractions.NullLogger<LoggingSmsSender>()));

        var p = disp.Providers();
        Assert.Equal("None", p.Email);
        Assert.False(p.EmailExternal);

        var r = await disp.SendEmailAsync("a@b.com", "Hi", "Body");
        Assert.True(r.Success);
        Assert.Equal(nameof(DeliveryStatus.Logged), r.Status);   // no external provider => Logged, not Sent
        Assert.Equal(1, await db.NotificationOutbox.CountAsync());
    }

    [Fact]
    public async Task External_sender_marks_sent_and_failure_marks_failed()
    {
        using var db = NewDb();
        var ok = new NotificationDispatcher(db, new FakeEmail(true), new FakeSms());
        var good = await ok.SendEmailAsync("a@b.com", "s", "b");
        Assert.Equal(nameof(DeliveryStatus.Sent), good.Status);

        using var db2 = NewDb();
        var bad = new NotificationDispatcher(db2, new FakeEmail(false), new FakeSms());
        var fail = await bad.SendEmailAsync("a@b.com", "s", "b");
        Assert.False(fail.Success);
        Assert.Equal(nameof(DeliveryStatus.Failed), fail.Status);
        var row = await db2.NotificationOutbox.SingleAsync();
        Assert.Equal("boom", row.Error);
    }

    [Fact]
    public async Task Broadcast_notice_emails_active_students_with_an_address()
    {
        using var db = NewDb();
        var prog = new Programme { Id = 1, Code = "P", Name = "P" };
        db.Students.AddRange(
            new Student { StudentNumber = "S1", FirstName = "A", LastName = "A", Programme = prog, Status = StudentStatus.Active, Email = "s1@uni.edu" },
            new Student { StudentNumber = "S2", FirstName = "B", LastName = "B", Programme = prog, Status = StudentStatus.Active, Email = null },      // no address → skipped
            new Student { StudentNumber = "S3", FirstName = "C", LastName = "C", Programme = prog, Status = StudentStatus.Withdrawn, Email = "s3@uni.edu" }); // inactive → skipped
        db.Notices.Add(new Notice { Id = 7, Title = "Exams", Body = "Start Monday", Audience = NoticeAudience.Students });
        await db.SaveChangesAsync();

        var email = new FakeEmail(true);
        var disp = new NotificationDispatcher(db, email, new FakeSms());
        var n = await disp.BroadcastNoticeAsync(7);

        Assert.Equal(1, n);
        Assert.Single(email.Sent);
        Assert.Equal("s1@uni.edu", email.Sent[0].To);
        Assert.Equal(1, await db.NotificationOutbox.CountAsync());
    }
}
