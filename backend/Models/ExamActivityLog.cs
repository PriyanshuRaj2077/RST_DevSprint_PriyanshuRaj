using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class ExamActivityLog
{
    public Guid Id { get; set; }

    public Guid ExamId { get; set; }
    public Examination Exam { get; set; } = null!;

    public Guid AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public ActivityEventType EventType { get; set; }

    [Required]
    [MaxLength(32)]
    public string Source { get; set; } = "Browser";

    public bool IsViolation { get; set; } = true;

    [MaxLength(500)]
    public string? Details { get; set; }

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
