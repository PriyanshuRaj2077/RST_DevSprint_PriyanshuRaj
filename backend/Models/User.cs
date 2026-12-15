using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class User
{
    public Guid Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<Subject> CreatedSubjects { get; set; } = new List<Subject>();
    public ICollection<Question> CreatedQuestions { get; set; } = new List<Question>();
    public ICollection<Examination> CreatedExaminations { get; set; } = new List<Examination>();
    public ICollection<ExamAssignment> StudentAssignments { get; set; } = new List<ExamAssignment>();
    public ICollection<ExamAssignment> AssignedExams { get; set; } = new List<ExamAssignment>();
    public ICollection<ExamAttempt> ExamAttempts { get; set; } = new List<ExamAttempt>();
    public ICollection<ExamResult> ExamResults { get; set; } = new List<ExamResult>();
    public ICollection<ExamActivityLog> ActivityLogs { get; set; } = new List<ExamActivityLog>();
}
