using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class MonitoringService
{
    private static readonly HashSet<ActivityEventType> AllowedBrowserEventTypes =
    [
        ActivityEventType.TabSwitch,
        ActivityEventType.WindowBlur,
        ActivityEventType.FullscreenExit,
        ActivityEventType.CopyPaste,
        ActivityEventType.ContextMenu
    ];

    private readonly AppDbContext _db;

    public MonitoringService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<MonitoringEventResponseDto> LogEventAsync(
        CreateMonitoringEventRequestDto request,
        Guid studentId)
    {
        var eventType = ParseBrowserEventType(request.EventType);

        var attempt = await _db.ExamAttempts
            .FirstOrDefaultAsync(a => a.Id == request.AttemptId)
            ?? throw new NotFoundException($"Exam attempt '{request.AttemptId}' was not found.");

        if (attempt.StudentId != studentId)
        {
            throw new ForbiddenException("You do not have access to this exam attempt.");
        }

        if (attempt.Status != AttemptStatus.InProgress)
        {
            throw new BadRequestException("Activity events can only be logged for an in-progress attempt.");
        }

        string? details = null;
        if (!string.IsNullOrWhiteSpace(request.Details))
        {
            details = request.Details.Trim();
            if (details.Length > 1000)
            {
                throw new BadRequestException("Details must not exceed 1000 characters.");
            }
        }

        var now = DateTime.UtcNow;
        var log = new ExamActivityLog
        {
            Id = Guid.NewGuid(),
            AttemptId = attempt.Id,
            StudentId = studentId,
            EventType = eventType,
            Details = details,
            OccurredAt = now
        };

        if (eventType == ActivityEventType.TabSwitch)
        {
            attempt.TabSwitchCount++;
        }

        _db.ExamActivityLogs.Add(log);
        await _db.SaveChangesAsync();

        return new MonitoringEventResponseDto
        {
            Id = log.Id,
            AttemptId = log.AttemptId,
            StudentId = log.StudentId,
            EventType = log.EventType.ToString(),
            Details = log.Details,
            OccurredAtUtc = log.OccurredAt
        };
    }

    public async Task<ExamMonitoringReportDto> GetExamMonitoringAsync(
        Guid examId,
        Guid currentUserId,
        bool isAdmin)
    {
        var exam = await _db.Examinations
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == examId)
            ?? throw new NotFoundException($"Examination '{examId}' was not found.");

        if (!isAdmin && exam.CreatedById != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to view monitoring logs for this examination.");
        }

        var attempts = await _db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Student)
            .Where(a => a.ExamId == examId)
            .ToListAsync();

        var logs = await _db.ExamActivityLogs
            .AsNoTracking()
            .Include(l => l.Student)
            .Where(l => l.Attempt.ExamId == examId)
            .OrderBy(l => l.OccurredAt)
            .ToListAsync();

        var logsByAttemptId = logs
            .GroupBy(l => l.AttemptId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var summaries = new List<StudentMonitoringSummaryDto>(attempts.Count);
        foreach (var attempt in attempts)
        {
            logsByAttemptId.TryGetValue(attempt.Id, out var attemptLogs);
            attemptLogs ??= [];

            var tabSwitchCount = attemptLogs.Count(l => l.EventType is ActivityEventType.TabSwitch or ActivityEventType.TabSwitched);
            var windowBlurCount = attemptLogs.Count(l => l.EventType is ActivityEventType.WindowBlur or ActivityEventType.WindowBlurred);
            var fullscreenExitCount = attemptLogs.Count(l => l.EventType == ActivityEventType.FullscreenExit);
            var copyPasteCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CopyPaste);
            var contextMenuCount = attemptLogs.Count(l => l.EventType == ActivityEventType.ContextMenu);
            var totalEvents = tabSwitchCount + windowBlurCount + fullscreenExitCount + copyPasteCount + contextMenuCount;

            summaries.Add(new StudentMonitoringSummaryDto
            {
                StudentId = attempt.StudentId,
                StudentName = attempt.Student.FullName,
                Email = attempt.Student.Email,
                AttemptId = attempt.Id,
                TabSwitchCount = tabSwitchCount,
                WindowBlurCount = windowBlurCount,
                FullscreenExitCount = fullscreenExitCount,
                CopyPasteCount = copyPasteCount,
                ContextMenuCount = contextMenuCount,
                TotalEvents = totalEvents
            });
        }

        return new ExamMonitoringReportDto
        {
            Disclaimer = "Browser activity monitoring is best-effort and provides review signals only.",
            StudentSummaries = summaries
                .OrderByDescending(s => s.TotalEvents)
                .ThenBy(s => s.StudentName)
                .ToList(),
            Logs = logs.Select(l => new MonitoringLogItemDto
            {
                Id = l.Id,
                AttemptId = l.AttemptId,
                StudentId = l.StudentId,
                StudentName = l.Student.FullName,
                Email = l.Student.Email,
                EventType = l.EventType.ToString(),
                OccurredAtUtc = l.OccurredAt,
                Details = l.Details
            }).ToList()
        };
    }

    private static ActivityEventType ParseBrowserEventType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || int.TryParse(value.Trim(), out _)
            || !Enum.TryParse<ActivityEventType>(value.Trim(), ignoreCase: true, out var parsed)
            || !AllowedBrowserEventTypes.Contains(parsed))
        {
            throw new BadRequestException(
                "EventType must be one of: TabSwitch, WindowBlur, FullscreenExit, CopyPaste, ContextMenu.");
        }

        return parsed;
    }
}
