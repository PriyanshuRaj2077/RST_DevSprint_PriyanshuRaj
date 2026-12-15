namespace ExamSphere.Api.Models;

public class ExamQuestion
{
    public Guid ExamId { get; set; }
    public Examination Exam { get; set; } = null!;

    public Guid QuestionId { get; set; }
    public Question Question { get; set; } = null!;

    public int OrderIndex { get; set; }
}
