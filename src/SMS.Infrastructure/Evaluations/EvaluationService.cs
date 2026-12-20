using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.Infrastructure.Evaluations;

public record AnswerInput(int QuestionId, int? Rating, string? Text);
public record QuestionResult(int QuestionId, string Text, string Type, double? AverageRating, int RatingCount,
    IReadOnlyList<int> Distribution, IReadOnlyList<string> Comments);
public record SectionEvaluation(int CourseSectionId, string Course, string? Instructor, int Responses,
    double? OverallAverage, IReadOnlyList<QuestionResult> Questions);

/// <summary>Course &amp; instructor evaluations: a configurable question set, anonymous per-section
/// submissions (with a separate completion record to stop double-submission), and results reporting
/// — per-question averages and distributions for ratings, and the free-text comments.</summary>
public class EvaluationService
{
    private readonly SmsDbContext _db;
    public EvaluationService(SmsDbContext db) => _db = db;

    public async Task<IReadOnlyList<EvaluationQuestion>> QuestionsAsync(bool activeOnly = true, CancellationToken ct = default)
    {
        var q = _db.EvaluationQuestions.AsNoTracking().AsQueryable();
        if (activeOnly) q = q.Where(x => x.Active);
        return await q.OrderBy(x => x.SortOrder).ThenBy(x => x.Id).ToListAsync(ct);
    }

    public async Task<EvaluationQuestion> AddQuestionAsync(string text, EvalQuestionType type, CancellationToken ct = default)
    {
        var order = (await _db.EvaluationQuestions.MaxAsync(x => (int?)x.SortOrder, ct) ?? 0) + 1;
        var q = new EvaluationQuestion { Text = text, Type = type, SortOrder = order };
        _db.EvaluationQuestions.Add(q); await _db.SaveChangesAsync(ct); return q;
    }

    public async Task<bool> HasCompletedAsync(int sectionId, int studentId, CancellationToken ct = default)
        => await _db.EvaluationCompletions.AnyAsync(c => c.CourseSectionId == sectionId && c.StudentId == studentId, ct);

    public async Task SubmitAsync(int sectionId, int studentId, IEnumerable<AnswerInput> answers, CancellationToken ct = default)
    {
        if (!await _db.CourseSections.AnyAsync(s => s.Id == sectionId, ct)) throw new InvalidOperationException("Section not found.");
        // Only a student who is/was enrolled in the section may evaluate it.
        bool enrolled = await _db.Enrollments.AnyAsync(e => e.StudentId == studentId && e.CourseSectionId == sectionId
            && e.Status != EnrollmentStatus.Dropped, ct);
        if (!enrolled) throw new InvalidOperationException("Only students enrolled in this section can evaluate it.");
        if (await HasCompletedAsync(sectionId, studentId, ct)) throw new InvalidOperationException("You have already submitted this evaluation.");

        var response = new EvaluationResponse { CourseSectionId = sectionId };
        foreach (var a in answers)
            response.Answers.Add(new EvaluationAnswer { EvaluationQuestionId = a.QuestionId, Rating = a.Rating, Text = string.IsNullOrWhiteSpace(a.Text) ? null : a.Text.Trim() });
        _db.EvaluationResponses.Add(response);                                   // anonymous content
        _db.EvaluationCompletions.Add(new EvaluationCompletion { CourseSectionId = sectionId, StudentId = studentId });  // who, kept separate
        await _db.SaveChangesAsync(ct);
    }

    public async Task<SectionEvaluation> ResultsAsync(int sectionId, CancellationToken ct = default)
    {
        var sec = await _db.CourseSections.AsNoTracking().Include(s => s.Course).Include(s => s.StaffFaculty)
            .FirstOrDefaultAsync(s => s.Id == sectionId, ct) ?? throw new InvalidOperationException("Section not found.");
        var questions = await QuestionsAsync(false, ct);
        var answers = await _db.EvaluationAnswers.AsNoTracking()
            .Where(a => a.EvaluationResponse.CourseSectionId == sectionId).ToListAsync(ct);
        int responses = await _db.EvaluationResponses.CountAsync(r => r.CourseSectionId == sectionId, ct);

        var results = new List<QuestionResult>();
        foreach (var q in questions)
        {
            var qa = answers.Where(a => a.EvaluationQuestionId == q.Id).ToList();
            if (q.Type == EvalQuestionType.Rating)
            {
                var ratings = qa.Where(a => a.Rating is >= 1 and <= 5).Select(a => a.Rating!.Value).ToList();
                var dist = Enumerable.Range(1, 5).Select(n => ratings.Count(r => r == n)).ToList();
                results.Add(new QuestionResult(q.Id, q.Text, "Rating",
                    ratings.Count == 0 ? null : Math.Round(ratings.Average(), 2), ratings.Count, dist, Array.Empty<string>()));
            }
            else
            {
                var comments = qa.Where(a => !string.IsNullOrWhiteSpace(a.Text)).Select(a => a.Text!).ToList();
                results.Add(new QuestionResult(q.Id, q.Text, "Text", null, 0, Array.Empty<int>(), comments));
            }
        }
        var allRatings = answers.Where(a => a.Rating is >= 1 and <= 5).Select(a => a.Rating!.Value).ToList();
        double? overall = allRatings.Count == 0 ? null : Math.Round(allRatings.Average(), 2);
        var instructor = sec.StaffFaculty is null ? null : $"{sec.StaffFaculty.FirstName} {sec.StaffFaculty.LastName}";
        return new SectionEvaluation(sectionId, $"{sec.Course.Code} {sec.Course.Title}", instructor, responses, overall, results);
    }
}
