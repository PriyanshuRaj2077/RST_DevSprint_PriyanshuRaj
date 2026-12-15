using System.ComponentModel.DataAnnotations;

namespace ExamSphere.Api.Models;

public class Examination
{
    public Guid Id { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    public Guid SubjectId { get; set; }
    public Subject Subject { get; set; } = null!;

    public Guid CreatedById { get; set; }
    public User CreatedBy { get; set; } = null!;

    public DateTime StartTimeUtc { get; set; }

    public DateTime EndTimeUtc { get; set; }

    public int DurationMinutes { get; set; }

    public int TotalMarks { get; set; }

    public int PassingMarks { get; set; }

    public bool IsPublished { get; set; }

    public bool ResultsPublished { get; set; }

    public bool AllowAnswerReview { get; set; } = true;

    public ExamStrictness StrictnessLevel { get; set; } = ExamStrictness.Standard;

    public bool EnableCameraMonitoring { get; set; }

    public bool RequireCameraToStart { get; set; }

    public FullscreenPolicy FullscreenPolicy { get; set; } = FullscreenPolicy.WarnOnly;

    public bool TrackTabSwitch { get; set; } = true;

    public bool BlockCopyPaste { get; set; } = true;

    public int? MaxViolationsBeforeAutoSubmit { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public ICollection<ExamQuestion> ExamQuestions { get; set; } = new List<ExamQuestion>();
    public ICollection<ExamAssignment> Assignments { get; set; } = new List<ExamAssignment>();
    public ICollection<ExamAttempt> Attempts { get; set; } = new List<ExamAttempt>();
    public ICollection<ExamResult> Results { get; set; } = new List<ExamResult>();
}
