namespace ExamSphere.Api.DTOs;

public class QuestionOptionInputDto
{
    public string OptionText { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
}

public class QuestionOptionAdminDto
{
    public Guid Id { get; set; }
    public string OptionText { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int OrderIndex { get; set; }
}

public class QuestionOptionStudentDto
{
    public Guid Id { get; set; }
    public string OptionText { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
}

public class CreateQuestionRequestDto
{
    public Guid SubjectId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Medium";
    public int Marks { get; set; } = 2;
    public string? Explanation { get; set; }
    public List<QuestionOptionInputDto> Options { get; set; } = new();
}

public class UpdateQuestionRequestDto
{
    public Guid SubjectId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Medium";
    public int Marks { get; set; } = 2;
    public string? Explanation { get; set; }
    public List<QuestionOptionInputDto> Options { get; set; } = new();
}

public class QuestionAdminDto
{
    public Guid Id { get; set; }
    public Guid SubjectId { get; set; }
    public string SubjectName { get; set; } = string.Empty;
    public Guid CreatedById { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public int Marks { get; set; }
    public string? Explanation { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<QuestionOptionAdminDto> Options { get; set; } = new();
}

public class QuestionStudentDto
{
    public Guid Id { get; set; }
    public Guid SubjectId { get; set; }
    public string Text { get; set; } = string.Empty;
    public string Difficulty { get; set; } = string.Empty;
    public int Marks { get; set; }
    public int OrderIndex { get; set; }
    public List<QuestionOptionStudentDto> Options { get; set; } = new();
}
