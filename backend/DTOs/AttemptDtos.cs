namespace ExamSphere.Api.DTOs;

public class StudentExamListItemDto
{
    public Guid ExamId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public int TotalMarks { get; set; }
    public int PassingMarks { get; set; }
    public DateTime ScheduledStartUtc { get; set; }
    public DateTime ScheduledEndUtc { get; set; }
    public int DurationMinutes { get; set; }
    public DateTime ServerUtcNow { get; set; }
    public Guid? AttemptId { get; set; }
    public string? AttemptStatus { get; set; }
    public string WindowStatus { get; set; } = string.Empty;
    public ProctoringPolicyDto ProctoringPolicy { get; set; } = new();
}

public class SavedAnswerDto
{
    public Guid QuestionId { get; set; }
    public Guid? SelectedOptionId { get; set; }
}

public class AttemptStateDto
{
    public Guid AttemptId { get; set; }
    public Guid ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string? Instructions { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartedAtUtc { get; set; }
    public DateTime EffectiveDeadlineUtc { get; set; }
    public DateTime ServerUtcNow { get; set; }
    public int RemainingSeconds { get; set; }
    public int ViolationCount { get; set; }
    public ProctoringPolicyDto ProctoringPolicy { get; set; } = new();
    public List<QuestionStudentDto> Questions { get; set; } = new();
    public List<SavedAnswerDto> SavedAnswers { get; set; } = new();
}

public class SaveAnswerRequestDto
{
    public Guid QuestionId { get; set; }
    public Guid? SelectedOptionId { get; set; }
}

public class SaveAnswerResponseDto
{
    public Guid QuestionId { get; set; }
    public Guid? SelectedOptionId { get; set; }
    public DateTime SavedAtUtc { get; set; }
}

public class AttemptResultSummaryDto
{
    public int Score { get; set; }
    public int TotalMarks { get; set; }
    public decimal Percentage { get; set; }
    public bool IsPassed { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int UnansweredCount { get; set; }
    public DateTime EvaluatedAtUtc { get; set; }
}

public class SubmitAttemptResponseDto
{
    public Guid AttemptId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime SubmittedAtUtc { get; set; }
    public bool ResultsPublished { get; set; }
    public AttemptResultSummaryDto? Result { get; set; }
}
