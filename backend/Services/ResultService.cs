using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class ResultService
{
    private readonly AppDbContext _db;

    public ResultService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<StudentMyResultDto>> GetMyResultsAsync(Guid studentId)
    {
        return await _db.ExamResults
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.Exam.ResultsPublished)
            .OrderByDescending(r => r.EvaluatedAt)
            .Select(r => new StudentMyResultDto
            {
                ExamId = r.ExamId,
                AttemptId = r.AttemptId,
                ExamTitle = r.Exam.Title,
                SubjectName = r.Exam.Subject.Name,
                ObtainedMarks = r.Score,
                TotalMarks = r.TotalMarks,
                PassingMarks = r.Exam.PassingMarks,
                Percentage = r.Percentage,
                IsPassed = r.IsPassed,
                CorrectCount = r.CorrectCount,
                WrongCount = r.WrongCount,
                UnansweredCount = r.UnansweredCount,
                AllowAnswerReview = r.Exam.AllowAnswerReview,
                AttemptStatus = r.Attempt.Status.ToString(),
                EvaluatedAtUtc = r.EvaluatedAt
            })
            .ToListAsync();
    }

    public async Task<StudentResultDetailDto> GetMyResultDetailAsync(Guid examId, Guid studentId)
    {
        var result = await _db.ExamResults
            .AsNoTracking()
            .Include(r => r.Exam)
                .ThenInclude(e => e.Subject)
            .Include(r => r.Exam)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
                        .ThenInclude(q => q.Options)
            .Include(r => r.Attempt)
                .ThenInclude(a => a.Answers)
            .FirstOrDefaultAsync(r => r.ExamId == examId && r.StudentId == studentId)
            ?? throw new NotFoundException($"Published result for examination '{examId}' was not found.");

        if (!result.Exam.ResultsPublished)
        {
            throw new ForbiddenException("Results for this examination have not been published yet.");
        }

        if (!result.Exam.AllowAnswerReview)
        {
            throw new ForbiddenException("Question-by-question answer review is disabled for this examination.");
        }

        var answersByQuestionId = result.Attempt.Answers
            .ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);

        var questionItems = result.Exam.ExamQuestions
            .OrderBy(eq => eq.OrderIndex)
            .Select(eq =>
            {
                var q = eq.Question;
                answersByQuestionId.TryGetValue(q.Id, out var selectedOptionId);

                var orderedOptions = q.Options
                    .OrderBy(o => o.OrderIndex)
                    .ToList();

                var correctOption = orderedOptions.FirstOrDefault(o => o.IsCorrect);
                var selectedOption = selectedOptionId.HasValue
                    ? orderedOptions.FirstOrDefault(o => o.Id == selectedOptionId.Value)
                    : null;

                string status;
                int awardedMarks;
                if (selectedOption is null)
                {
                    status = "Unanswered";
                    awardedMarks = 0;
                }
                else if (selectedOption.IsCorrect)
                {
                    status = "Correct";
                    awardedMarks = q.Marks;
                }
                else
                {
                    status = "Wrong";
                    awardedMarks = 0;
                }

                return new StudentQuestionReviewItemDto
                {
                    QuestionId = q.Id,
                    OrderIndex = eq.OrderIndex,
                    Text = q.Text,
                    Difficulty = q.Difficulty.ToString(),
                    Marks = q.Marks,
                    AwardedMarks = awardedMarks,
                    Status = status,
                    SelectedOptionId = selectedOptionId,
                    CorrectOptionId = correctOption?.Id ?? Guid.Empty,
                    Explanation = q.Explanation,
                    Options = orderedOptions.Select(o => new StudentQuestionReviewOptionDto
                    {
                        Id = o.Id,
                        OptionText = o.Text,
                        OrderIndex = o.OrderIndex,
                        IsCorrect = o.IsCorrect,
                        IsSelected = selectedOptionId.HasValue && o.Id == selectedOptionId.Value
                    }).ToList()
                };
            })
            .ToList();

        return new StudentResultDetailDto
        {
            ExamId = result.ExamId,
            AttemptId = result.AttemptId,
            ExamTitle = result.Exam.Title,
            SubjectName = result.Exam.Subject.Name,
            ObtainedMarks = result.Score,
            TotalMarks = result.TotalMarks,
            PassingMarks = result.Exam.PassingMarks,
            Percentage = result.Percentage,
            IsPassed = result.IsPassed,
            CorrectCount = result.CorrectCount,
            WrongCount = result.WrongCount,
            UnansweredCount = result.UnansweredCount,
            AttemptStatus = result.Attempt.Status.ToString(),
            EvaluatedAtUtc = result.EvaluatedAt,
            Questions = questionItems
        };
    }

    public async Task<ExamResultsReportDto> GetExamResultsAsync(Guid examId, Guid currentUserId, bool isAdmin)
    {
        var exam = await _db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examId)
            ?? throw new NotFoundException($"Examination '{examId}' was not found.");

        if (!isAdmin && exam.CreatedById != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to view results for this examination.");
        }

        var totalAssigned = await _db.ExamAssignments
            .AsNoTracking()
            .CountAsync(a => a.ExamId == examId);

        var totalAttempted = await _db.ExamAttempts
            .AsNoTracking()
            .CountAsync(a => a.ExamId == examId);

        var results = await _db.ExamResults
            .AsNoTracking()
            .Include(r => r.Student)
            .Include(r => r.Attempt)
            .Where(r => r.ExamId == examId)
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Attempt.SubmittedAt)
            .ToListAsync();

        var passedCount = results.Count(r => r.IsPassed);
        var failedCount = results.Count - passedCount;
        var averagePercentage = results.Count > 0
            ? Math.Round(results.Average(r => r.Percentage), 2)
            : 0m;

        return new ExamResultsReportDto
        {
            Summary = new ExamResultsSummaryDto
            {
                ExamId = exam.Id,
                ExamTitle = exam.Title,
                ResultsPublished = exam.ResultsPublished,
                AllowAnswerReview = exam.AllowAnswerReview,
                TotalAssigned = totalAssigned,
                TotalAttempted = totalAttempted,
                PassedCount = passedCount,
                FailedCount = failedCount,
                AveragePercentage = averagePercentage
            },
            Results = results.Select(r => new ExamStudentResultRowDto
            {
                StudentId = r.StudentId,
                StudentName = r.Student.FullName,
                Email = r.Student.Email,
                AttemptId = r.AttemptId,
                AttemptStatus = r.Attempt.Status.ToString(),
                ObtainedMarks = r.Score,
                TotalMarks = r.TotalMarks,
                Percentage = r.Percentage,
                IsPassed = r.IsPassed,
                SubmittedAtUtc = r.Attempt.SubmittedAt
            }).ToList()
        };
    }
}
