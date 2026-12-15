using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class DashboardService
{
    private readonly AppDbContext _db;

    public DashboardService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(Guid currentUserId, bool isAdmin)
    {
        var examQuery = _db.Examinations
            .AsNoTracking()
            .Include(e => e.Subject)
            .AsQueryable();

        if (!isAdmin)
        {
            examQuery = examQuery.Where(e => e.CreatedById == currentUserId);
        }

        var exams = await examQuery
            .OrderByDescending(e => e.StartTimeUtc)
            .ToListAsync();

        var examIds = exams.Select(e => e.Id).ToList();

        var totalStudents = isAdmin
            ? await _db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Student && u.IsActive)
            : await _db.ExamAssignments
                .AsNoTracking()
                .Where(a => examIds.Contains(a.ExamId) && a.Student.IsActive)
                .Select(a => a.StudentId)
                .Distinct()
                .CountAsync();

        var totalExaminers = isAdmin
            ? await _db.Users.AsNoTracking().CountAsync(u => u.Role == UserRole.Examiner && u.IsActive)
            : 1;

        var assignmentCounts = await _db.ExamAssignments
            .AsNoTracking()
            .Where(a => examIds.Contains(a.ExamId))
            .GroupBy(a => a.ExamId)
            .Select(g => new { ExamId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ExamId, x => x.Count);

        var attemptCounts = await _db.ExamAttempts
            .AsNoTracking()
            .Where(a => examIds.Contains(a.ExamId))
            .GroupBy(a => a.ExamId)
            .Select(g => new { ExamId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ExamId, x => x.Count);

        var resultStats = await _db.ExamResults
            .AsNoTracking()
            .Where(r => examIds.Contains(r.ExamId))
            .GroupBy(r => r.ExamId)
            .Select(g => new
            {
                ExamId = g.Key,
                PassedCount = g.Count(r => r.IsPassed),
                FailedCount = g.Count(r => !r.IsPassed)
            })
            .ToDictionaryAsync(x => x.ExamId);

        var activityRows = await _db.ExamActivityLogs
            .AsNoTracking()
            .Where(l => examIds.Contains(l.Attempt.ExamId))
            .Select(l => new { l.Attempt.ExamId, l.EventType })
            .ToListAsync();

        var activityCountByExamId = activityRows
            .GroupBy(l => l.ExamId)
            .ToDictionary(g => g.Key, g => g.Count());

        var now = DateTime.UtcNow;

        var participation = exams.Select(e =>
        {
            assignmentCounts.TryGetValue(e.Id, out var assignedCount);
            attemptCounts.TryGetValue(e.Id, out var attemptedCount);
            resultStats.TryGetValue(e.Id, out var res);
            activityCountByExamId.TryGetValue(e.Id, out var totalActivityEvents);

            return new ExamParticipationDto
            {
                ExamId = e.Id,
                Title = e.Title,
                SubjectName = e.Subject.Name,
                ScheduledStartUtc = e.StartTimeUtc,
                ScheduledEndUtc = e.EndTimeUtc,
                IsPublished = e.IsPublished,
                ResultsPublished = e.ResultsPublished,
                AssignedCount = assignedCount,
                AttemptedCount = attemptedCount,
                PassedCount = res?.PassedCount ?? 0,
                FailedCount = res?.FailedCount ?? 0,
                TotalActivityEvents = totalActivityEvents
            };
        }).ToList();

        return new DashboardSummaryDto
        {
            TotalStudents = totalStudents,
            TotalExaminers = totalExaminers,
            TotalExams = exams.Count,
            UpcomingExams = exams.Count(e => now < e.StartTimeUtc),
            ActiveExams = exams.Count(e => e.StartTimeUtc <= now && now < e.EndTimeUtc),
            CompletedExams = exams.Count(e => now >= e.EndTimeUtc),
            ExamParticipation = participation,
            ActivitySummary = new DashboardActivitySummaryDto
            {
                TotalTabSwitches = activityRows.Count(l => l.EventType is ActivityEventType.TabSwitch or ActivityEventType.TabSwitched),
                TotalWindowBlurs = activityRows.Count(l => l.EventType is ActivityEventType.WindowBlur or ActivityEventType.WindowBlurred),
                TotalFullscreenExits = activityRows.Count(l => l.EventType == ActivityEventType.FullscreenExit),
                TotalCopyPastes = activityRows.Count(l => l.EventType == ActivityEventType.CopyPaste),
                TotalContextMenus = activityRows.Count(l => l.EventType == ActivityEventType.ContextMenu),
                AudioNoiseCount = activityRows.Count(l => l.EventType == ActivityEventType.AudioNoiseDetected),
                TotalCameraAlerts = activityRows.Count(l => l.EventType is ActivityEventType.CameraNoFace or ActivityEventType.CameraMultipleFaces or ActivityEventType.CameraObstructed or ActivityEventType.CameraDisconnected),
                TotalCameraSummaries = activityRows.Count(l => l.EventType == ActivityEventType.CameraSummary)
            }
        };
    }
}
