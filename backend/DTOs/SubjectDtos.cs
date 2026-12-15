namespace ExamSphere.Api.DTOs;

public class SubjectResponseDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid CreatedById { get; set; }
    public DateTime CreatedAt { get; set; }
    public int QuestionCount { get; set; }
    public int ExamCount { get; set; }
}

public class CreateSubjectRequestDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class UpdateSubjectRequestDto
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}
