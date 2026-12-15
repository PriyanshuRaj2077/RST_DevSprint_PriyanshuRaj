namespace ExamSphere.Api.Models;

public class ExamAssignment
{
    public Guid Id { get; set; }

    public Guid ExamId { get; set; }
    public Examination Exam { get; set; } = null!;

    public Guid StudentId { get; set; }
    public User Student { get; set; } = null!;

    public Guid AssignedById { get; set; }
    public User AssignedBy { get; set; } = null!;

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}
