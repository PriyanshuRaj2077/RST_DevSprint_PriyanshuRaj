using ExamSphere.Api.Data;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class EvaluationService
{
    private readonly AppDbContext _db;

    public EvaluationService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ExamResult> FinalizeAndEvaluateAsync(
        Guid attemptId,
        bool isAutoFinalized,
        CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        // Lock the attempt row to serialize concurrent sweeper and user-triggered finalizations.
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT 1 FROM \"ExamAttempts\" WHERE \"Id\" = {attemptId} FOR UPDATE",
            ct);

        var attempt = await _db.ExamAttempts
            .Include(a => a.Exam)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
                        .ThenInclude(q => q.Options)
            .Include(a => a.Answers)
            .Include(a => a.Result)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct)
            ?? throw new NotFoundException($"Exam attempt '{attemptId}' was not found.");

        if (attempt.Status != AttemptStatus.InProgress)
        {
            if (isAutoFinalized)
            {
                var existingResult = attempt.Result
                    ?? await _db.ExamResults.FirstOrDefaultAsync(r => r.AttemptId == attemptId, ct)
                    ?? throw new InvalidOperationException($"Attempt '{attemptId}' is finalized without an ExamResult.");
                await tx.CommitAsync(ct);
                return existingResult;
            }

            throw new ConflictException("This attempt has already been finalized.");
        }

        var answersByQuestionId = attempt.Answers
            .ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);

        var obtainedMarks = 0;
        var correctCount = 0;
        var wrongCount = 0;
        var unansweredCount = 0;

        foreach (var examQuestion in attempt.Exam.ExamQuestions)
        {
            var question = examQuestion.Question;
            if (!answersByQuestionId.TryGetValue(question.Id, out var selectedOptionId) || !selectedOptionId.HasValue)
            {
                unansweredCount++;
                continue;
            }

            var selectedOption = question.Options.FirstOrDefault(o => o.Id == selectedOptionId.Value);
            if (selectedOption is not null && selectedOption.IsCorrect)
            {
                obtainedMarks += question.Marks;
                correctCount++;
            }
            else
            {
                wrongCount++;
            }
        }

        var totalMarks = attempt.Exam.TotalMarks;
        var percentage = totalMarks > 0
            ? Math.Round((obtainedMarks / (decimal)totalMarks) * 100m, 2)
            : 0m;
        var isPassed = obtainedMarks >= attempt.Exam.PassingMarks;
        var now = DateTime.UtcNow;

        attempt.Status = isAutoFinalized ? AttemptStatus.TimedOut : AttemptStatus.Submitted;
        attempt.SubmittedAt = now;

        var result = attempt.Result
            ?? await _db.ExamResults.FirstOrDefaultAsync(r => r.AttemptId == attemptId, ct);

        if (result is null)
        {
            result = new ExamResult
            {
                Id = Guid.NewGuid(),
                AttemptId = attempt.Id,
                ExamId = attempt.ExamId,
                StudentId = attempt.StudentId,
                Score = obtainedMarks,
                TotalMarks = totalMarks,
                Percentage = percentage,
                IsPassed = isPassed,
                CorrectCount = correctCount,
                WrongCount = wrongCount,
                UnansweredCount = unansweredCount,
                EvaluatedAt = now
            };
            _db.ExamResults.Add(result);
        }

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return result;
    }
}
