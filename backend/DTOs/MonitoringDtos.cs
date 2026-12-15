namespace ExamSphere.Api.DTOs;

public class CreateMonitoringEventRequestDto
{
    public Guid AttemptId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? Details { get; set; }
}

public class MonitoringEventResponseDto
{
    public Guid Id { get; set; }
    public Guid AttemptId { get; set; }
    public Guid StudentId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime OccurredAtUtc { get; set; }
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
    public int TotalEvents { get; set; }
}

public class MonitoringLogItemDto
{
    public Guid Id { get; set; }
    public Guid AttemptId { get; set; }
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public DateTime OccurredAtUtc { get; set; }
    public string? Details { get; set; }
}

public class ExamMonitoringReportDto
{
    public string Disclaimer { get; set; } = "Browser activity monitoring is best-effort and provides review signals only.";
    public List<StudentMonitoringSummaryDto> StudentSummaries { get; set; } = new();
    public List<MonitoringLogItemDto> Logs { get; set; } = new();
}
