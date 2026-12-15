using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class ExamActivityLog
{
    public Guid Id { get; set; }

    public Guid AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public ActivityEventType EventType { get; set; }

    [Required]
    [MaxLength(32)]
    public string Source { get; set; } = "Browser";

    public bool IsViolation { get; set; } = true;

    [MaxLength(1000)]
    public string? Details { get; set; }

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}
