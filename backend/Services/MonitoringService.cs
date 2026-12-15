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
        ActivityEventType.ContextMenu,
        ActivityEventType.AudioNoiseDetected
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
        var isCameraEvent = eventType.ToString().StartsWith("Camera", StringComparison.Ordinal);
        var source = isCameraEvent ? "Camera" : "Browser";

        if (!string.IsNullOrWhiteSpace(request.Source)
            && !request.Source.Trim().Equals("Browser", StringComparison.OrdinalIgnoreCase)
            && !request.Source.Trim().Equals("Camera", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException("Source must be either 'Browser' or 'Camera'.");
        }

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

        var details = ValidateAndSanitizeDetails(request.Details);
        var isViolation = ComputeIsViolation(attempt.Exam, eventType, isCameraEvent);

        var now = DateTime.UtcNow;
        var log = new ExamActivityLog
        {
            Id = Guid.NewGuid(),
            ExamId = attempt.ExamId,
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
        string? message = null;

        if (isViolation && maxViolations.HasValue && violationCount >= maxViolations.Value)
        {
            await _evaluationService.FinalizeAndEvaluateAsync(attempt.Id, isAutoFinalized: true);
            autoFinalized = true;
            message = "Maximum violations reached. Attempt automatically finalized.";
        }

        return new MonitoringEventResponseDto
        {
            Id = log.Id,
            EventType = log.EventType.ToString(),
            Source = log.Source,
            IsViolation = log.IsViolation,
            ViolationCount = violationCount,
            MaxViolations = maxViolations,
            AutoFinalized = autoFinalized,
            Message = message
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
            .Where(l => l.ExamId == examId)
            .OrderBy(l => l.OccurredAt)
            .ToListAsync();

        var logsByAttemptId = logs
            .GroupBy(l => l.AttemptId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var summaries = attempts
            .Select(attempt =>
            {
                logsByAttemptId.TryGetValue(attempt.Id, out var attemptLogs);
                attemptLogs ??= [];
                var counts = ComputeCounts(attemptLogs);

                return new StudentMonitoringSummaryDto
                {
                    StudentId = attempt.StudentId,
                    StudentName = attempt.Student.FullName,
                    Email = attempt.Student.Email,
                    AttemptId = attempt.Id,
                    TabSwitchCount = counts.TabSwitchCount,
                    WindowBlurCount = counts.WindowBlurCount,
                    FullscreenExitCount = counts.FullscreenExitCount,
                    CopyPasteCount = counts.CopyPasteCount,
                    ContextMenuCount = counts.ContextMenuCount,
                    AudioNoiseCount = counts.AudioNoiseCount,
                    CameraNoFaceCount = counts.CameraNoFaceCount,
                    CameraMultipleFacesCount = counts.CameraMultipleFacesCount,
                    CameraObstructedCount = counts.CameraObstructedCount,
                    CameraDisconnectedCount = counts.CameraDisconnectedCount,
                    TotalCameraAlerts = counts.CameraNoFaceCount
                        + counts.CameraMultipleFacesCount
                        + counts.CameraObstructedCount
                        + counts.CameraDisconnectedCount,
                    TotalViolations = counts.TotalViolations,
                    TotalEvents = counts.TotalEvents
                };
            })
            .OrderByDescending(s => s.TotalViolations)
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
            .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == studentId);

        User? studentUser = attempt?.Student;
        if (studentUser is null)
        {
            var assignment = await _db.ExamAssignments
                .AsNoTracking()
                .Include(a => a.Student)
                .FirstOrDefaultAsync(a => a.ExamId == examId && a.StudentId == studentId)
                ?? throw new NotFoundException($"Student '{studentId}' is neither assigned to nor attempted examination '{examId}'.");
            studentUser = assignment.Student;
        }

        var logs = await _db.ExamActivityLogs
            .AsNoTracking()
            .Include(l => l.Student)
            .Where(l => l.ExamId == examId && l.StudentId == studentId)
            .OrderByDescending(l => l.OccurredAt)
            .ToListAsync();

        return new StudentExamMonitoringDetailDto
        {
            Disclaimer = "Browser and camera monitoring is best-effort and provides review signals only.",
            Student = new StudentDrilldownInfoDto
            {
                StudentId = studentUser.Id,
                StudentName = studentUser.FullName,
                Email = studentUser.Email,
                AttemptId = attempt?.Id,
                AttemptStatus = attempt?.Status.ToString(),
                StartedAtUtc = attempt?.StartedAt,
                SubmittedAtUtc = attempt?.SubmittedAt
            },
            Counts = ComputeCounts(logs),
            Logs = logs.Select(MapToLogItem).ToList()
        };
    }

    private static bool ComputeIsViolation(Examination exam, ActivityEventType eventType, bool isCameraEvent)
    {
        if (eventType is ActivityEventType.CameraSummary or ActivityEventType.AudioNoiseDetected)
        {
            return false;
        }

        if (isCameraEvent)
        {
            return exam.EnableCameraMonitoring;
        }

        return eventType switch
        {
            ActivityEventType.TabSwitch or ActivityEventType.WindowBlur => exam.TrackTabSwitch,
            ActivityEventType.CopyPaste or ActivityEventType.ContextMenu => exam.BlockCopyPaste,
            ActivityEventType.FullscreenExit => exam.FullscreenPolicy != FullscreenPolicy.Off,
            _ => true
        };
    }

    private static StudentDrilldownCountsDto ComputeCounts(List<ExamActivityLog> logs)
    {
        var tabSwitchCount = logs.Count(l => l.EventType is ActivityEventType.TabSwitch or ActivityEventType.TabSwitched);
        var windowBlurCount = logs.Count(l => l.EventType is ActivityEventType.WindowBlur or ActivityEventType.WindowBlurred);
        var fullscreenExitCount = logs.Count(l => l.EventType == ActivityEventType.FullscreenExit);
        var copyPasteCount = logs.Count(l => l.EventType == ActivityEventType.CopyPaste);
        var contextMenuCount = logs.Count(l => l.EventType == ActivityEventType.ContextMenu);
        var audioNoiseCount = logs.Count(l => l.EventType == ActivityEventType.AudioNoiseDetected);
        var cameraNoFaceCount = logs.Count(l => l.EventType == ActivityEventType.CameraNoFace);
        var cameraMultipleFacesCount = logs.Count(l => l.EventType == ActivityEventType.CameraMultipleFaces);
        var cameraObstructedCount = logs.Count(l => l.EventType == ActivityEventType.CameraObstructed);
        var cameraDisconnectedCount = logs.Count(l => l.EventType == ActivityEventType.CameraDisconnected);
        var cameraSummaryCount = logs.Count(l => l.EventType == ActivityEventType.CameraSummary);
        var totalViolations = logs.Count(l => l.IsViolation);

        var totalEvents = tabSwitchCount + windowBlurCount + fullscreenExitCount + copyPasteCount + contextMenuCount
            + audioNoiseCount + cameraNoFaceCount + cameraMultipleFacesCount + cameraObstructedCount
            + cameraDisconnectedCount + cameraSummaryCount;

        return new StudentDrilldownCountsDto
        {
            TabSwitchCount = tabSwitchCount,
            WindowBlurCount = windowBlurCount,
            FullscreenExitCount = fullscreenExitCount,
            CopyPasteCount = copyPasteCount,
            ContextMenuCount = contextMenuCount,
            AudioNoiseCount = audioNoiseCount,
            CameraNoFaceCount = cameraNoFaceCount,
            CameraMultipleFacesCount = cameraMultipleFacesCount,
            CameraObstructedCount = cameraObstructedCount,
            CameraDisconnectedCount = cameraDisconnectedCount,
            CameraSummaryCount = cameraSummaryCount,
            TotalViolations = totalViolations,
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
        Source = l.Source,
        EventType = l.EventType.ToString(),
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
                "EventType must be one of: TabSwitch, WindowBlur, FullscreenExit, CopyPaste, ContextMenu, AudioNoiseDetected, CameraNoFace, CameraMultipleFaces, CameraObstructed, CameraDisconnected, CameraSummary.");
        }

        return parsed;
    }

    private static string? ValidateAndSanitizeDetails(string? rawDetails)
    {
        if (string.IsNullOrWhiteSpace(rawDetails))
        {
            return null;
        }

        var trimmed = rawDetails.Trim();
        if (trimmed.Contains("data:image", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("data:video", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains(";base64,", StringComparison.OrdinalIgnoreCase))
        {
            throw new BadRequestException(
                "Media blobs and base64 image payloads are strictly forbidden; store plain-text summaries only.");
        }

        if (trimmed.Length > 500)
        {
            throw new BadRequestException("Details must not exceed 500 characters.");
        }

        return trimmed;
    }
}
