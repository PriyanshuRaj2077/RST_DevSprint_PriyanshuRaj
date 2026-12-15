using ExamSphere.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync())
        {
            return;
        }

        var hasher = new PasswordHasher<User>();
        var now = DateTime.UtcNow;

        var admin = new User
        {
            Id = Guid.NewGuid(),
            FullName = "System Administrator",
            Email = "admin@examsphere.dev",
            Role = UserRole.Admin,
            IsActive = true,
            CreatedAt = now
        };
        admin.PasswordHash = hasher.HashPassword(admin, "Admin@12345");

        var examiner = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Dr. Elena Vance",
            Email = "examiner@examsphere.dev",
            Role = UserRole.Examiner,
            IsActive = true,
            CreatedAt = now
        };
        examiner.PasswordHash = hasher.HashPassword(examiner, "Examiner@12345");

        var student1 = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Aarav Sharma",
            Email = "student1@examsphere.dev",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now
        };
        student1.PasswordHash = hasher.HashPassword(student1, "Student@12345");

        var student2 = new User
        {
            Id = Guid.NewGuid(),
            FullName = "Maya Patel",
            Email = "student2@examsphere.dev",
            Role = UserRole.Student,
            IsActive = true,
            CreatedAt = now
        };
        student2.PasswordHash = hasher.HashPassword(student2, "Student@12345");

        db.Users.AddRange(admin, examiner, student1, student2);

        var subject = new Subject
        {
            Id = Guid.NewGuid(),
            Name = "Database & .NET Fundamentals",
            Description = "Core relational database concepts, PostgreSQL indexing, and ASP.NET Core / EF Core fundamentals.",
            CreatedById = examiner.Id,
            CreatedAt = now
        };
        db.Subjects.Add(subject);

        var questions = new List<Question>
        {
            CreateMcq(
                subject.Id,
                examiner.Id,
                "Which PostgreSQL constraint guarantees that all values in a column or group of columns are distinct across rows?",
                DifficultyLevel.Easy,
                2,
                "A UNIQUE constraint (backed by a unique B-tree index) enforces distinctness across rows.",
                now,
                ("UNIQUE", true),
                ("CHECK", false),
                ("DEFAULT", false),
                ("NOT NULL", false)
            ),
            CreateMcq(
                subject.Id,
                examiner.Id,
                "In Entity Framework Core, which method disables change tracking for read-only queries to improve performance?",
                DifficultyLevel.Easy,
                2,
                "AsNoTracking() tells EF Core not to track returned entities in the DbContext change tracker.",
                now,
                ("AsNoTracking()", true),
                ("AsSplitQuery()", false),
                ("IgnoreAutoIncludes()", false),
                ("UseQueryTrackingBehavior()", false)
            ),
            CreateMcq(
                subject.Id,
                examiner.Id,
                "Which ASP.NET Core service lifetime creates a single instance per HTTP request?",
                DifficultyLevel.Medium,
                2,
                "Scoped services are created once per client request (or scope) and disposed at the end of the request.",
                now,
                ("Scoped", true),
                ("Transient", false),
                ("Singleton", false),
                ("Static", false)
            ),
            CreateMcq(
                subject.Id,
                examiner.Id,
                "Why is DeleteBehavior.Restrict often preferred over Cascade on multiple foreign keys referencing a Users table?",
                DifficultyLevel.Medium,
                2,
                "Restrict prevents unintended cascading deletions and avoids cyclic or multiple-cascade-path errors.",
                now,
                ("It prevents accidental mass deletes and cyclic cascade path errors", true),
                ("It automatically archives deleted user records into a shadow table", false),
                ("It disables foreign key enforcement at the PostgreSQL level", false),
                ("It converts GUID foreign keys into nullable integers", false)
            ),
            CreateMcq(
                subject.Id,
                examiner.Id,
                "In PostgreSQL MVCC, which isolation level prevents dirty reads, non-repeatable reads, and phantom reads?",
                DifficultyLevel.Hard,
                2,
                "Serializable is the strictest ANSI SQL isolation level and guarantees serial execution equivalence.",
                now,
                ("Serializable", true),
                ("Read Committed", false),
                ("Read Uncommitted", false),
                ("Repeatable Read", false)
            )
        };

        db.Questions.AddRange(questions);

        var exam = new Examination
        {
            Id = Guid.NewGuid(),
            Title = "Database & .NET Core Assessment",
            Description = "Diagnostic assessment covering PostgreSQL schema design, EF Core tracking, and ASP.NET Core fundamentals.",
            SubjectId = subject.Id,
            CreatedById = examiner.Id,
            StartTimeUtc = now.AddMinutes(-15),
            EndTimeUtc = now.AddHours(4),
            DurationMinutes = 30,
            TotalMarks = 10,
            PassingMarks = 6,
            IsPublished = true,
            ResultsPublished = true,
            CreatedAt = now
        };
        db.Examinations.Add(exam);

        for (var i = 0; i < questions.Count; i++)
        {
            db.ExamQuestions.Add(new ExamQuestion
            {
                ExamId = exam.Id,
                QuestionId = questions[i].Id,
                OrderIndex = i + 1
            });
        }

        db.ExamAssignments.AddRange(
            new ExamAssignment
            {
                Id = Guid.NewGuid(),
                ExamId = exam.Id,
                StudentId = student1.Id,
                AssignedById = examiner.Id,
                AssignedAt = now
            },
            new ExamAssignment
            {
                Id = Guid.NewGuid(),
                ExamId = exam.Id,
                StudentId = student2.Id,
                AssignedById = examiner.Id,
                AssignedAt = now
            }
        );

        await db.SaveChangesAsync();
    }

    private static Question CreateMcq(
        Guid subjectId,
        Guid createdById,
        string text,
        DifficultyLevel difficulty,
        int marks,
        string explanation,
        DateTime createdAt,
        params (string Text, bool IsCorrect)[] options)
    {
        var questionId = Guid.NewGuid();
        var question = new Question
        {
            Id = questionId,
            SubjectId = subjectId,
            CreatedById = createdById,
            Text = text,
            Difficulty = difficulty,
            Marks = marks,
            Explanation = explanation,
            CreatedAt = createdAt
        };

        for (var i = 0; i < options.Length; i++)
        {
            question.Options.Add(new QuestionOption
            {
                Id = Guid.NewGuid(),
                QuestionId = questionId,
                Text = options[i].Text,
                IsCorrect = options[i].IsCorrect,
                OrderIndex = i + 1
            });
        }

        return question;
    }
}
