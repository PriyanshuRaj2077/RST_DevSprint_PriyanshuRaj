using ExamSphere.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<Examination> Examinations => Set<Examination>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamAssignment> ExamAssignments => Set<ExamAssignment>();
    public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
    public DbSet<StudentAnswer> StudentAnswers => Set<StudentAnswer>();
    public DbSet<ExamResult> ExamResults => Set<ExamResult>();
    public DbSet<ExamActivityLog> ExamActivityLogs => Set<ExamActivityLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(32);
        });

        modelBuilder.Entity<Subject>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.Name).IsUnique();
            entity.HasOne(s => s.CreatedBy)
                .WithMany(u => u.CreatedSubjects)
                .HasForeignKey(s => s.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Question>(entity =>
        {
            entity.HasKey(q => q.Id);
            entity.Property(q => q.Difficulty).HasConversion<string>().HasMaxLength(32);

            entity.HasOne(q => q.Subject)
                .WithMany(s => s.Questions)
                .HasForeignKey(q => q.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(q => q.CreatedBy)
                .WithMany(u => u.CreatedQuestions)
                .HasForeignKey(q => q.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<QuestionOption>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.HasOne(o => o.Question)
                .WithMany(q => q.Options)
                .HasForeignKey(o => o.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Examination>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.StrictnessLevel)
                .HasConversion<string>()
                .HasMaxLength(32)
                .HasDefaultValue(ExamStrictness.Standard)
                .ValueGeneratedNever();
            entity.Property(e => e.FullscreenPolicy)
                .HasConversion<string>()
                .HasMaxLength(32)
                .HasDefaultValue(FullscreenPolicy.WarnOnly)
                .ValueGeneratedNever();
            entity.Property(e => e.EnableCameraMonitoring).HasDefaultValue(false).ValueGeneratedNever();
            entity.Property(e => e.RequireCameraToStart).HasDefaultValue(false).ValueGeneratedNever();
            entity.Property(e => e.TrackTabSwitch).HasDefaultValue(true).ValueGeneratedNever();
            entity.Property(e => e.BlockCopyPaste).HasDefaultValue(true).ValueGeneratedNever();
            entity.Property(e => e.AllowAnswerReview).HasDefaultValue(true).ValueGeneratedNever();
            entity.HasOne(e => e.Subject)
                .WithMany(s => s.Examinations)
                .HasForeignKey(e => e.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.CreatedBy)
                .WithMany(u => u.CreatedExaminations)
                .HasForeignKey(e => e.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamQuestion>(entity =>
        {
            entity.HasKey(eq => new { eq.ExamId, eq.QuestionId });

            entity.HasOne(eq => eq.Exam)
                .WithMany(e => e.ExamQuestions)
                .HasForeignKey(eq => eq.ExamId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(eq => eq.Question)
                .WithMany(q => q.ExamQuestions)
                .HasForeignKey(eq => eq.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAssignment>(entity =>
        {
            entity.HasKey(ea => ea.Id);
            entity.HasIndex(ea => new { ea.ExamId, ea.StudentId }).IsUnique();

            entity.HasOne(ea => ea.Exam)
                .WithMany(e => e.Assignments)
                .HasForeignKey(ea => ea.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(ea => ea.Student)
                .WithMany(u => u.StudentAssignments)
                .HasForeignKey(ea => ea.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(ea => ea.AssignedBy)
                .WithMany(u => u.AssignedExams)
                .HasForeignKey(ea => ea.AssignedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamAttempt>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => new { a.ExamId, a.StudentId }).IsUnique();
            entity.Property(a => a.Status).HasConversion<string>().HasMaxLength(32);

            entity.HasOne(a => a.Exam)
                .WithMany(e => e.Attempts)
                .HasForeignKey(a => a.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Student)
                .WithMany(u => u.ExamAttempts)
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StudentAnswer>(entity =>
        {
            entity.HasKey(sa => sa.Id);
            entity.HasIndex(sa => new { sa.AttemptId, sa.QuestionId }).IsUnique();

            entity.HasOne(sa => sa.Attempt)
                .WithMany(a => a.Answers)
                .HasForeignKey(sa => sa.AttemptId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sa => sa.Question)
                .WithMany(q => q.StudentAnswers)
                .HasForeignKey(sa => sa.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sa => sa.SelectedOption)
                .WithMany(o => o.StudentAnswers)
                .HasForeignKey(sa => sa.SelectedOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamResult>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.AttemptId).IsUnique();
            entity.Property(r => r.Percentage).HasPrecision(5, 2);

            entity.HasOne(r => r.Attempt)
                .WithOne(a => a.Result)
                .HasForeignKey<ExamResult>(r => r.AttemptId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Exam)
                .WithMany(e => e.Results)
                .HasForeignKey(r => r.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(r => r.Student)
                .WithMany(u => u.ExamResults)
                .HasForeignKey(r => r.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExamActivityLog>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => new { l.ExamId, l.StudentId, l.OccurredAt });
            entity.Property(l => l.EventType).HasConversion<string>().HasMaxLength(32);
            entity.Property(l => l.Source).HasMaxLength(32).HasDefaultValue("Browser").ValueGeneratedNever();
            entity.Property(l => l.IsViolation).HasDefaultValue(true).ValueGeneratedNever();

            entity.HasOne(l => l.Exam)
                .WithMany()
                .HasForeignKey(l => l.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.Attempt)
                .WithMany(a => a.ActivityLogs)
                .HasForeignKey(l => l.AttemptId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.Student)
                .WithMany(u => u.ActivityLogs)
                .HasForeignKey(l => l.StudentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
