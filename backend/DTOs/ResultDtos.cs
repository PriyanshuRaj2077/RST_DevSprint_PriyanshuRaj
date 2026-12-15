namespace ExamSphere.Api.DTOs;

public class StudentMyResultDto
{
    public Guid ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public int ObtainedMarks { get; set; }
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool IsPassed { get; set; }
    public string AttemptStatus { get; set; } = string.Empty;
    public DateTime EvaluatedAtUtc { get; set; }
}

public class ExamResultsSummaryDto
{
    public Guid ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public bool ResultsPublished { get; set; }
    public int TotalAssigned { get; set; }
    public int TotalAttempted { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public decimal AveragePercentage { get; set; }
}

public class ExamStudentResultRowDto
{
    public Guid StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public Guid AttemptId { get; set; }
    public string AttemptStatus { get; set; } = string.Empty;
    public int ObtainedMarks { get; set; }
    public int TotalMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool IsPassed { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
}

public class ExamResultsReportDto
{
    public ExamResultsSummaryDto Summary { get; set; } = new();
    public List<ExamStudentResultRowDto> Results { get; set; } = new();
}
