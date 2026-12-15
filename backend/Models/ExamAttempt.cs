namespace ExamSphere.Api.Models;

public class ExamAttempt
{
    public Guid Id { get; set; }

    public Guid ExamId { get; set; }
    public Examination Exam { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime? SubmittedAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public int TabSwitchCount { get; set; }

    public ICollection<StudentAnswer> Answers { get; set; } = new List<StudentAnswer>();
    public ExamResult? Result { get; set; }
    public ICollection<ExamActivityLog> ActivityLogs { get; set; } = new List<ExamActivityLog>();
}
