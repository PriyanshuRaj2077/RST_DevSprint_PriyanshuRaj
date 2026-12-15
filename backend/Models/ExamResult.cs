namespace ExamSphere.Api.Models;

public class ExamResult
{
    public Guid Id { get; set; }

    public Guid AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public Guid ExamId { get; set; }
    public Examination Exam { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public int Score { get; set; }

    public int TotalMarks { get; set; }

    public decimal Percentage { get; set; }

    public bool IsPassed { get; set; }

    public int CorrectCount { get; set; }

    public int WrongCount { get; set; }

    public int UnansweredCount { get; set; }

    public DateTime EvaluatedAt { get; set; } = DateTime.UtcNow;
}
