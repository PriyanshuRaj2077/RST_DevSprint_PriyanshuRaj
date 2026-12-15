namespace ExamSphere.Api.DTOs;

public class ExamProctoringConfigDto
{
    public string StrictnessLevel { get; set; } = "Standard";
    public bool EnableCameraMonitoring { get; set; }
    public bool RequireCameraToStart { get; set; }
    public string FullscreenPolicy { get; set; } = "WarnOnly";
    public bool TrackTabSwitch { get; set; } = true;
    public bool BlockCopyPaste { get; set; } = true;
    public int? MaxViolationsBeforeAutoSubmit { get; set; }
}

public class UpdateExamProctoringRequestDto
{
    public string StrictnessLevel { get; set; } = "Standard";
    public bool? EnableCameraMonitoring { get; set; }
    public bool? RequireCameraToStart { get; set; }
    public string? FullscreenPolicy { get; set; }
    public bool? TrackTabSwitch { get; set; }
    public bool? BlockCopyPaste { get; set; }
    public int? MaxViolationsBeforeAutoSubmit { get; set; }
}

public class CreateExamRequestDto
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid SubjectId { get; set; }
    public DateTime ScheduledStartUtc { get; set; }
    public DateTime ScheduledEndUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public int PassingMarks { get; set; }
    public List<Guid> QuestionIds { get; set; } = new();
    public UpdateExamProctoringRequestDto? Proctoring { get; set; }
}

public class UpdateExamRequestDto
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid SubjectId { get; set; }
    public DateTime ScheduledStartUtc { get; set; }
    public DateTime ScheduledEndUtc { get; set; }
    public int? DurationMinutes { get; set; }
    public int PassingMarks { get; set; }
    public List<Guid> QuestionIds { get; set; } = new();
    public UpdateExamProctoringRequestDto? Proctoring { get; set; }
}

public class ExamSummaryDto
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public Guid CreatedById { get; set; }
    public DateTime ScheduledStartUtc { get; set; }
    public DateTime ScheduledEndUtc { get; set; }
    public int DurationMinutes { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public bool IsPublished { get; set; }
    public bool ResultsPublished { get; set; }
    public int QuestionCount { get; set; }
    public int AssignedStudentCount { get; set; }
    public string Status { get; set; } = string.Empty;
    public ExamProctoringConfigDto Proctoring { get; set; } = new();
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class AssignedStudentDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime AssignedAt { get; set; }
}

public class ExamDetailDto : ExamSummaryDto
{
    public List<QuestionAdminDto> Questions { get; set; } = new();
    public List<AssignedStudentDto> AssignedStudents { get; set; } = new();
}

public class AssignStudentsRequestDto
{
    public List<Guid> StudentIds { get; set; } = new();
}

public class AssignStudentsResponseDto
{
    public Guid ExamId { get; set; }
    public int NewlyAssignedCount { get; set; }
    public int TotalAssignedCount { get; set; }
}

public class StudentLookupDto
{
    public Guid Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
}
