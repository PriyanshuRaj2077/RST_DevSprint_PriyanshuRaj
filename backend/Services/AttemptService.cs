using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class AttemptService
{
    private readonly AppDbContext _db;
    private readonly EvaluationService _evaluationService;

    public AttemptService(AppDbContext db, EvaluationService evaluationService)
    {
        _db = db;
        _evaluationService = evaluationService;
    }

    public async Task<List<StudentExamListItemDto>> GetStudentExamsAsync(Guid studentId)
    {
        var assignments = await _db.ExamAssignments
            .AsNoTracking()
            .Include(a => a.Exam)
                .ThenInclude(e => e.Subject)
            .Where(a => a.StudentId == studentId && a.Exam.IsPublished)
            .OrderBy(a => a.Exam.StartTimeUtc)
            .ToListAsync();

        var attemptsByExamId = await _db.ExamAttempts
            .AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .ToDictionaryAsync(a => a.ExamId);

        var now = DateTime.UtcNow;
        var results = new List<StudentExamListItemDto>(assignments.Count);

        foreach (var assignment in assignments)
        {
            var exam = assignment.Exam;
            attemptsByExamId.TryGetValue(exam.Id, out var attempt);

            string windowStatus;
            if (attempt is not null && attempt.Status is AttemptStatus.Submitted or AttemptStatus.TimedOut or AttemptStatus.Evaluated)
            {
                windowStatus = "Completed";
            }
            else if ((now >= exam.StartTimeUtc && now < exam.EndTimeUtc)
                || (attempt is not null && attempt.Status == AttemptStatus.InProgress && now < attempt.ExpiresAt))
            {
                windowStatus = "Active";
            }
            else if (now < exam.StartTimeUtc)
            {
                windowStatus = "Upcoming";
            }
            else
            {
                windowStatus = "Missed";
            }

            results.Add(new StudentExamListItemDto
            {
                ExamId = exam.Id,
                Title = exam.Title,
                Description = exam.Description,
                SubjectName = exam.Subject?.Name ?? string.Empty,
                TotalMarks = exam.TotalMarks,
                PassingMarks = exam.PassingMarks,
                ScheduledStartUtc = exam.StartTimeUtc,
                ScheduledEndUtc = exam.EndTimeUtc,
                DurationMinutes = exam.DurationMinutes,
                ServerUtcNow = now,
                AttemptId = attempt?.Id,
                AttemptStatus = attempt?.Status.ToString(),
                WindowStatus = windowStatus,
                ProctoringPolicy = ExamService.MapProctoringPolicy(exam)
            });
        }

        return results;
    }

    public async Task<AttemptStateDto> StartOrResumeAttemptAsync(Guid examId, Guid studentId)
    {
        var exam = await _db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examId);

        if (exam is null || !exam.IsPublished)
        {
            throw new NotFoundException($"Published examination '{examId}' was not found.");
        }

        var isAssigned = await _db.ExamAssignments
            .AsNoTracking()
            .AnyAsync(a => a.ExamId == examId && a.StudentId == studentId);

        if (!isAssigned)
        {
            throw new ForbiddenException("You are not assigned to this examination.");
        }

        var existingAttempt = await _db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == studentId);

        var now = DateTime.UtcNow;

        if (existingAttempt is not null)
        {
            if (existingAttempt.Status == AttemptStatus.InProgress)
            {
                if (now < existingAttempt.ExpiresAt)
                {
                    return await BuildAttemptStateDtoAsync(existingAttempt.Id);
                }

                await _evaluationService.FinalizeAndEvaluateAsync(existingAttempt.Id, isAutoFinalized: true);
                throw new ConflictException("Examination time has expired and your attempt was finalized.");
            }

            throw new ConflictException("You have already completed this examination.");
        }

        if (now < exam.StartTimeUtc)
        {
            throw new BadRequestException("Examination has not started yet.");
        }

        if (now >= exam.EndTimeUtc)
        {
            throw new BadRequestException("Examination window has closed.");
        }

        var durationEnd = exam.DurationMinutes > 0
            ? now.AddMinutes(exam.DurationMinutes)
            : exam.EndTimeUtc;
        var effectiveDeadline = durationEnd < exam.EndTimeUtc ? durationEnd : exam.EndTimeUtc;

        var attempt = new ExamAttempt
        {
            Id = Guid.NewGuid(),
            ExamId = examId,
            StudentId = studentId,
            Status = AttemptStatus.InProgress,
            StartedAt = now,
            ExpiresAt = effectiveDeadline,
            TabSwitchCount = 0
        };

        _db.ExamAttempts.Add(attempt);
        await _db.SaveChangesAsync();

        return await BuildAttemptStateDtoAsync(attempt.Id);
    }

    public async Task<AttemptStateDto> GetAttemptStateAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Exam attempt '{attemptId}' was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        if (attempt.Status == AttemptStatus.InProgress && DateTime.UtcNow >= attempt.ExpiresAt)
        {
            await _evaluationService.FinalizeAndEvaluateAsync(attemptId, isAutoFinalized: true);
        }

        return await BuildAttemptStateDtoAsync(attemptId);
    }

    public async Task<SaveAnswerResponseDto> SaveAnswerAsync(
        Guid attemptId,
        Guid studentId,
        SaveAnswerRequestDto request)
    {
        var attempt = await _db.ExamAttempts
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Exam attempt '{attemptId}' was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw new ConflictException("Cannot save answers for a finalized attempt.");
        }

        var now = DateTime.UtcNow;
        if (now >= attempt.ExpiresAt)
        {
            await _evaluationService.FinalizeAndEvaluateAsync(attemptId, isAutoFinalized: true);
            throw new ConflictException("Time expired. Attempt has been automatically finalized.");
        }

        var questionInExam = await _db.ExamQuestions
            .AsNoTracking()
            .AnyAsync(eq => eq.ExamId == attempt.ExamId && eq.QuestionId == request.QuestionId);

        if (!questionInExam)
        {
            throw new BadRequestException("Question does not belong to this examination.");
        }

        if (request.SelectedOptionId.HasValue)
        {
            var optionBelongsToQuestion = await _db.QuestionOptions
                .AsNoTracking()
                .AnyAsync(o => o.Id == request.SelectedOptionId.Value && o.QuestionId == request.QuestionId);

            if (!optionBelongsToQuestion)
            {
                throw new BadRequestException("Selected option does not belong to the specified question.");
            }
        }

        var existingAnswer = await _db.StudentAnswers
            .FirstOrDefaultAsync(sa => sa.AttemptId == attemptId && sa.QuestionId == request.QuestionId);

        if (existingAnswer is null)
        {
            _db.StudentAnswers.Add(new StudentAnswer
            {
                Id = Guid.NewGuid(),
                AttemptId = attemptId,
                QuestionId = request.QuestionId,
                SelectedOptionId = request.SelectedOptionId,
                IsMarkedForReview = false,
                AnsweredAt = now
            });
        }
        else
        {
            existingAnswer.SelectedOptionId = request.SelectedOptionId;
            existingAnswer.AnsweredAt = now;
        }

        await _db.SaveChangesAsync();

        return new SaveAnswerResponseDto
        {
            QuestionId = request.QuestionId,
            SelectedOptionId = request.SelectedOptionId,
            SavedAtUtc = now
        };
    }

    public async Task<SubmitAttemptResponseDto> SubmitAttemptAsync(Guid attemptId, Guid studentId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Exam)
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Exam attempt '{attemptId}' was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        var result = await _evaluationService.FinalizeAndEvaluateAsync(attemptId, isAutoFinalized: false);

        var finalizedAttempt = await _db.ExamAttempts
            .AsNoTracking()
            .FirstAsync(a => a.Id == attemptId);

        return new SubmitAttemptResponseDto
        {
            AttemptId = attemptId,
            Status = finalizedAttempt.Status.ToString(),
            SubmittedAtUtc = finalizedAttempt.SubmittedAt ?? result.EvaluatedAt,
            ResultsPublished = attempt.Exam.ResultsPublished,
            Result = attempt.Exam.ResultsPublished
                ? new AttemptResultSummaryDto
                {
                    Score = result.Score,
                    TotalMarks = result.TotalMarks,
                    Percentage = result.Percentage,
                    IsPassed = result.IsPassed,
                    CorrectCount = result.CorrectCount,
                    WrongCount = result.WrongCount,
                    UnansweredCount = result.UnansweredCount,
                    EvaluatedAtUtc = result.EvaluatedAt
                }
                : null
        };
    }

    private async Task<AttemptStateDto> BuildAttemptStateDtoAsync(Guid attemptId)
    {
        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .AsSplitQuery()
            .Include(a => a.Exam)
                .ThenInclude(e => e.ExamQuestions)
                    .ThenInclude(eq => eq.Question)
                        .ThenInclude(q => q.Options)
            .Include(a => a.Answers)
            .Include(a => a.ActivityLogs)
            .FirstOrDefaultAsync(a => a.Id == attemptId)
            ?? throw new NotFoundException($"Exam attempt '{attemptId}' was not found.");

        var now = DateTime.UtcNow;
        var remainingSeconds = attempt.Status == AttemptStatus.InProgress
            ? Math.Max(0, (int)(attempt.ExpiresAt - now).TotalSeconds)
            : 0;

        return new AttemptStateDto
        {
            AttemptId = attempt.Id,
            ExamId = attempt.ExamId,
            ExamTitle = attempt.Exam.Title,
            Instructions = attempt.Exam.Description,
            Status = attempt.Status.ToString(),
            StartedAtUtc = attempt.StartedAt,
            EffectiveDeadlineUtc = attempt.ExpiresAt,
            ServerUtcNow = now,
            RemainingSeconds = remainingSeconds,
            ViolationCount = attempt.ActivityLogs.Count(l => l.IsViolation),
            ProctoringPolicy = ExamService.MapProctoringPolicy(attempt.Exam),
            Questions = attempt.Exam.ExamQuestions
                .OrderBy(eq => eq.OrderIndex)
                .Select(eq => new QuestionStudentDto
                {
                    Id = eq.Question.Id,
                    SubjectId = eq.Question.SubjectId,
                    Text = eq.Question.Text,
                    Difficulty = eq.Question.Difficulty.ToString(),
                    Marks = eq.Question.Marks,
                    OrderIndex = eq.OrderIndex,
                    Options = eq.Question.Options
                        .OrderBy(o => o.OrderIndex)
                        .Select(o => new QuestionOptionStudentDto
                        {
                            Id = o.Id,
                            OptionText = o.Text,
                            OrderIndex = o.OrderIndex
                        })
                        .ToList()
                })
                .ToList(),
            SavedAnswers = attempt.Answers
                .Select(sa => new SavedAnswerDto
                {
                    QuestionId = sa.QuestionId,
                    SelectedOptionId = sa.SelectedOptionId
                })
                .ToList()
        };
    }
}
