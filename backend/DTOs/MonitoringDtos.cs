namespace ExamSphere.Api.DTOs;

public class CreateMonitoringEventRequestDto
{
    public Guid AttemptId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? Source { get; set; }
    public string? Details { get; set; }
}

public class MonitoringEventResponseDto
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Source { get; set; } = "Browser";
    public bool IsViolation { get; set; }
    public int ViolationCount { get; set; }
    public int? MaxViolations { get; set; }
    public bool AutoFinalized { get; set; }
    public string? Message { get; set; }
}

public class StudentMonitoringSummaryDto
{
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public Guid AttemptId { get; set; }
    public int TabSwitchCount { get; set; }
    public int WindowBlurCount { get; set; }
    public int FullscreenExitCount { get; set; }
    public int CopyPasteCount { get; set; }
    public int ContextMenuCount { get; set; }
    public int AudioNoiseCount { get; set; }
    public int CameraNoFaceCount { get; set; }
    public int CameraMultipleFacesCount { get; set; }
    public int CameraObstructedCount { get; set; }
    public int CameraDisconnectedCount { get; set; }
    public int TotalCameraAlerts { get; set; }
    public int TotalViolations { get; set; }
    public int TotalEvents { get; set; }
}

public class MonitoringLogItemDto
{
    public Guid Id { get; set; }
    public Guid AttemptId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Source { get; set; } = "Browser";
    public string EventType { get; set; } = string.Empty;
    public bool IsViolation { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public string? Details { get; set; }
}

public class ExamMonitoringReportDto
{
    public string Disclaimer { get; set; } = "Browser and camera monitoring is best-effort and provides review signals only.";
    public List<StudentMonitoringSummaryDto> StudentSummaries { get; set; } = new();
    public List<MonitoringLogItemDto> Logs { get; set; } = new();
}

public class StudentDrilldownInfoDto
{
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public Guid? AttemptId { get; set; }
    public string? AttemptStatus { get; set; }
    public DateTime? StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
}

public class StudentDrilldownCountsDto
{
    public int TabSwitchCount { get; set; }
    public int WindowBlurCount { get; set; }
    public int FullscreenExitCount { get; set; }
    public int CopyPasteCount { get; set; }
    public int ContextMenuCount { get; set; }
    public int AudioNoiseCount { get; set; }
    public int CameraNoFaceCount { get; set; }
    public int CameraMultipleFacesCount { get; set; }
    public int CameraObstructedCount { get; set; }
    public int CameraDisconnectedCount { get; set; }
    public int CameraSummaryCount { get; set; }
    public int TotalViolations { get; set; }
    public int TotalEvents { get; set; }
}

public class StudentExamMonitoringDetailDto
{
    public string Disclaimer { get; set; } = "Browser and camera monitoring is best-effort and provides review signals only.";
    public StudentDrilldownInfoDto Student { get; set; } = new();
    public StudentDrilldownCountsDto Counts { get; set; } = new();
    public List<MonitoringLogItemDto> Logs { get; set; } = new();
}
