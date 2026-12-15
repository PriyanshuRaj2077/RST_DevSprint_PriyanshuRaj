namespace ExamSphere.Api.Models;

public class StudentAnswer
{
    public Guid Id { get; set; }

    public Guid AttemptId { get; set; }
    public ExamAttempt Attempt { get; set; } = null!;

    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public Guid? SelectedOptionId { get; set; }
    public QuestionOption? SelectedOption { get; set; }

    public bool IsMarkedForReview { get; set; }

    public DateTime AnsweredAt { get; set; } = DateTime.UtcNow;
}
