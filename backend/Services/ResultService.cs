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
                ExamTitle = r.Exam.Title,
                SubjectName = r.Exam.Subject.Name,
                ObtainedMarks = r.Score,
                TotalMarks = r.TotalMarks,
                PassingMarks = r.Exam.PassingMarks,
                Percentage = r.Percentage,
                IsPassed = r.IsPassed,
                AttemptStatus = r.Attempt.Status.ToString(),
                EvaluatedAtUtc = r.EvaluatedAt
            })
            .ToListAsync();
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
