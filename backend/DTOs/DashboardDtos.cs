namespace ExamSphere.Api.DTOs;

public class ExamParticipationDto
{
    public Guid ExamId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public DateTime ScheduledStartUtc { get; set; }
    public DateTime ScheduledEndUtc { get; set; }
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public int AssignedCount { get; set; }
    public int AttemptedCount { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int TotalActivityEvents { get; set; }
}

public class DashboardActivitySummaryDto
{
    public int TotalTabSwitches { get; set; }
    public int TotalWindowBlurs { get; set; }
    public int TotalFullscreenExits { get; set; }
    public int TotalCopyPastes { get; set; }
    public int TotalContextMenus { get; set; }
    public int AudioNoiseCount { get; set; }
    public int TotalCameraAlerts { get; set; }
    public int TotalCameraSummaries { get; set; }
}

public class DashboardSummaryDto
{
    public int TotalStudents { get; set; }
    public int TotalExaminers { get; set; }
    public int TotalExams { get; set; }
    public int UpcomingExams { get; set; }
    public int ActiveExams { get; set; }
    public int CompletedExams { get; set; }
    public List<ExamParticipationDto> ExamParticipation { get; set; } = new();
    public DashboardActivitySummaryDto ActivitySummary { get; set; } = new();
}
