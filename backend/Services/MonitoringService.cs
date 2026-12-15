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

    private static readonly HashSet<ActivityEventType> AllowedCameraEventTypes =
    [
        ActivityEventType.CameraNoFace,
        ActivityEventType.CameraMultipleFaces,
        ActivityEventType.CameraObstructed,
        ActivityEventType.CameraDisconnected,
        ActivityEventType.CameraSummary
    ];

    private readonly AppDbContext _db;
    private readonly EvaluationService _evaluationService;

    public MonitoringService(AppDbContext db, EvaluationService evaluationService)
    {
        _db = db;
        _evaluationService = evaluationService;
    }

    public async Task<MonitoringEventResponseDto> LogEventAsync(
        CreateMonitoringEventRequestDto request,
        Guid studentId)
    {
        var eventType = ParseMonitoringEventType(request.EventType);
        var isCameraEvent = AllowedCameraEventTypes.Contains(eventType);
        var source = ResolveSource(request.Source, isCameraEvent);
        var isViolation = eventType != ActivityEventType.CameraSummary;

        var attempt = await _db.ExamAttempts
            .Include(a => a.Exam)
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

        var details = ValidateAndSanitizeDetails(request.Details, isCameraEvent);

        var now = DateTime.UtcNow;
        var log = new ExamActivityLog
        {
            Id = Guid.NewGuid(),
            AttemptId = attempt.Id,
            StudentId = studentId,
            EventType = eventType,
            Source = source,
            IsViolation = isViolation,
            Details = details,
            OccurredAt = now
        };

        if (eventType == ActivityEventType.TabSwitch)
        {
            attempt.TabSwitchCount++;
        }

        _db.ExamActivityLogs.Add(log);
        await _db.SaveChangesAsync();

        var violationCount = await _db.ExamActivityLogs
            .AsNoTracking()
            .CountAsync(l => l.AttemptId == attempt.Id && l.IsViolation);

        var maxViolations = attempt.Exam.MaxViolationsBeforeAutoSubmit;
        var autoFinalized = false;

        if (isViolation && maxViolations.HasValue && violationCount >= maxViolations.Value)
        {
            await _evaluationService.FinalizeAndEvaluateAsync(attempt.Id, isAutoFinalized: true);
            autoFinalized = true;
        }

        return new MonitoringEventResponseDto
        {
            Id = log.Id,
            AttemptId = log.AttemptId,
            StudentId = log.StudentId,
            EventType = log.EventType.ToString(),
            Source = log.Source,
            IsViolation = log.IsViolation,
            Details = log.Details,
            OccurredAtUtc = log.OccurredAt,
            ViolationCount = violationCount,
            MaxViolationsBeforeAutoSubmit = maxViolations,
            AutoFinalized = autoFinalized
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

        var summaries = attempts
            .Select(attempt =>
            {
                logsByAttemptId.TryGetValue(attempt.Id, out var attemptLogs);
                return BuildStudentSummary(attempt, attemptLogs ?? []);
            })
            .OrderByDescending(s => s.ViolationCount)
            .ThenByDescending(s => s.TotalEvents)
            .ThenBy(s => s.StudentName)
            .ToList();

        return new ExamMonitoringReportDto
        {
            Disclaimer = "Browser and camera monitoring is best-effort and provides review signals only.",
            StudentSummaries = summaries,
            Logs = logs.Select(MapToLogItem).ToList()
        };
    }

    public async Task<StudentExamMonitoringDetailDto> GetStudentMonitoringAsync(
        Guid examId,
        Guid studentId,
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

        var attempt = await _db.ExamAttempts
            .AsNoTracking()
            .Include(a => a.Student)
            .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == studentId)
            ?? throw new NotFoundException($"No attempt found for student '{studentId}' in examination '{examId}'.");

        var logs = await _db.ExamActivityLogs
            .AsNoTracking()
            .Include(l => l.Student)
            .Where(l => l.AttemptId == attempt.Id)
            .OrderBy(l => l.OccurredAt)
            .ToListAsync();

        return new StudentExamMonitoringDetailDto
        {
            Disclaimer = "Browser and camera monitoring is best-effort and provides review signals only.",
            ExamId = exam.Id,
            ExamTitle = exam.Title,
            AttemptId = attempt.Id,
            AttemptStatus = attempt.Status.ToString(),
            Summary = BuildStudentSummary(attempt, logs),
            Logs = logs.Select(MapToLogItem).ToList()
        };
    }

    private static StudentMonitoringSummaryDto BuildStudentSummary(
        ExamAttempt attempt,
        List<ExamActivityLog> attemptLogs)
    {
        var tabSwitchCount = attemptLogs.Count(l => l.EventType is ActivityEventType.TabSwitch or ActivityEventType.TabSwitched);
        var windowBlurCount = attemptLogs.Count(l => l.EventType is ActivityEventType.WindowBlur or ActivityEventType.WindowBlurred);
        var fullscreenExitCount = attemptLogs.Count(l => l.EventType == ActivityEventType.FullscreenExit);
        var copyPasteCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CopyPaste);
        var contextMenuCount = attemptLogs.Count(l => l.EventType == ActivityEventType.ContextMenu);
        var cameraNoFaceCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CameraNoFace);
        var cameraMultipleFacesCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CameraMultipleFaces);
        var cameraObstructedCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CameraObstructed);
        var cameraDisconnectedCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CameraDisconnected);
        var cameraSummaryCount = attemptLogs.Count(l => l.EventType == ActivityEventType.CameraSummary);
        var violationCount = attemptLogs.Count(l => l.IsViolation);

        var totalEvents = tabSwitchCount + windowBlurCount + fullscreenExitCount + copyPasteCount + contextMenuCount
            + cameraNoFaceCount + cameraMultipleFacesCount + cameraObstructedCount + cameraDisconnectedCount + cameraSummaryCount;

        return new StudentMonitoringSummaryDto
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
            CameraNoFaceCount = cameraNoFaceCount,
            CameraMultipleFacesCount = cameraMultipleFacesCount,
            CameraObstructedCount = cameraObstructedCount,
            CameraDisconnectedCount = cameraDisconnectedCount,
            CameraSummaryCount = cameraSummaryCount,
            ViolationCount = violationCount,
            TotalEvents = totalEvents
        };
    }

    private static MonitoringLogItemDto MapToLogItem(ExamActivityLog l) => new()
    {
        Id = l.Id,
        AttemptId = l.AttemptId,
        StudentId = l.StudentId,
        StudentName = l.Student.FullName,
        Email = l.Student.Email,
        EventType = l.EventType.ToString(),
        Source = l.Source,
        IsViolation = l.IsViolation,
        OccurredAtUtc = l.OccurredAt,
        Details = l.Details
    };

    private static ActivityEventType ParseMonitoringEventType(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || int.TryParse(value.Trim(), out _)
            || !Enum.TryParse<ActivityEventType>(value.Trim(), ignoreCase: true, out var parsed)
            || (!AllowedBrowserEventTypes.Contains(parsed) && !AllowedCameraEventTypes.Contains(parsed)))
        {
            throw new BadRequestException(
                "EventType must be one of: TabSwitch, WindowBlur, FullscreenExit, CopyPaste, ContextMenu, CameraNoFace, CameraMultipleFaces, CameraObstructed, CameraDisconnected, CameraSummary.");
        }

        return parsed;
    }

    private static string ResolveSource(string? rawSource, bool isCameraEvent)
    {
        if (string.IsNullOrWhiteSpace(rawSource))
        {
            return isCameraEvent ? "Camera" : "Browser";
        }

        var trimmed = rawSource.Trim();
        if (trimmed.Equals("Browser", StringComparison.OrdinalIgnoreCase))
        {
            return "Browser";
        }

        if (trimmed.Equals("Camera", StringComparison.OrdinalIgnoreCase))
        {
            return "Camera";
        }

        throw new BadRequestException("Source must be either 'Browser' or 'Camera'.");
    }

    private static string? ValidateAndSanitizeDetails(string? rawDetails, bool isCameraEvent)
    {
        if (string.IsNullOrWhiteSpace(rawDetails))
        {
            return isCameraEvent ? "Camera status signal recorded." : null;
        }

        var trimmed = rawDetails.Trim();
        if (trimmed.Contains("data:image/", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("data:video/", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains(";base64,", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException(
                "Media blobs and base64 image payloads are strictly forbidden; store plain-text summaries only.");
        }

        var maxLen = isCameraEvent ? 500 : 1000;
        if (trimmed.Length > maxLen)
        {
            throw new BadRequestException($"Details must not exceed {maxLen} characters.");
        }

        return trimmed;
    }
}
