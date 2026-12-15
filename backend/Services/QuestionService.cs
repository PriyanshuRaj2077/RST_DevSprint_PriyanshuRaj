using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class QuestionService
{
    private readonly AppDbContext _db;

    public QuestionService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<QuestionAdminDto>> GetAllAsync(Guid? subjectId, string? difficulty)
    {
        var query = _db.Questions
            .AsNoTracking()
            .Include(q => q.Subject)
            .Include(q => q.Options)
            .AsQueryable();

        if (subjectId.HasValue)
        {
            query = query.Where(q => q.SubjectId == subjectId.Value);
        }

        if (!string.IsNullOrWhiteSpace(difficulty))
        {
            var parsedDifficulty = ParseDifficulty(difficulty);
            query = query.Where(q => q.Difficulty == parsedDifficulty);
        }

        var questions = await query
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();

        return questions.Select(MapToAdminDto).ToList();
    }

    public async Task<QuestionAdminDto> GetByIdAsync(Guid id)
    {
        var question = await _db.Questions
            .AsNoTracking()
            .Include(q => q.Subject)
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id)
            ?? throw new NotFoundException($"Question '{id}' was not found.");

        return MapToAdminDto(question);
    }

    public async Task<QuestionAdminDto> CreateAsync(CreateQuestionRequestDto request, Guid currentUserId)
    {
        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId)
            ?? throw new NotFoundException($"Subject '{request.SubjectId}' was not found.");

        var (text, difficulty, marks, explanation, options) = ValidateQuestionInput(
            request.Text,
            request.Difficulty,
            request.Marks,
            request.Explanation,
            request.Options);

        var questionId = Guid.NewGuid();
        var question = new Question
        {
            Id = questionId,
            SubjectId = subject.Id,
            Subject = subject,
            CreatedById = currentUserId,
            Text = text,
            Difficulty = difficulty,
            Marks = marks,
            Explanation = explanation,
            CreatedAt = DateTime.UtcNow
        };

        for (var i = 0; i < options.Count; i++)
        {
            question.Options.Add(new QuestionOption
            {
                Id = Guid.NewGuid(),
                QuestionId = questionId,
                Text = options[i].OptionText,
                IsCorrect = options[i].IsCorrect,
                OrderIndex = i + 1
            });
        }

        _db.Questions.Add(new Question
        {
            Id = question.Id,
            SubjectId = question.SubjectId,
            CreatedById = question.CreatedById,
            Text = question.Text,
            Difficulty = question.Difficulty,
            Marks = question.Marks,
            Explanation = question.Explanation,
            CreatedAt = question.CreatedAt,
            Options = question.Options
        });

        await _db.SaveChangesAsync();

        return MapToAdminDto(question);
    }

    public async Task<QuestionAdminDto> UpdateAsync(Guid id, UpdateQuestionRequestDto request)
    {
        var question = await _db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id)
            ?? throw new NotFoundException($"Question '{id}' was not found.");

        var subject = await _db.Subjects
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SubjectId)
            ?? throw new NotFoundException($"Subject '{request.SubjectId}' was not found.");

        var (text, difficulty, marks, explanation, options) = ValidateQuestionInput(
            request.Text,
            request.Difficulty,
            request.Marks,
            request.Explanation,
            request.Options);

        question.SubjectId = subject.Id;
        question.Text = text;
        question.Difficulty = difficulty;
        question.Marks = marks;
        question.Explanation = explanation;
        question.UpdatedAt = DateTime.UtcNow;

        _db.QuestionOptions.RemoveRange(question.Options);

        var newOptions = new List<QuestionOption>(options.Count);
        for (var i = 0; i < options.Count; i++)
        {
            newOptions.Add(new QuestionOption
            {
                Id = Guid.NewGuid(),
                QuestionId = question.Id,
                Text = options[i].OptionText,
                IsCorrect = options[i].IsCorrect,
                OrderIndex = i + 1
            });
        }

        _db.QuestionOptions.AddRange(newOptions);
        await _db.SaveChangesAsync();

        question.Subject = subject;
        question.Options = newOptions;
        return MapToAdminDto(question);
    }

    public async Task DeleteAsync(Guid id)
    {
        var question = await _db.Questions.FirstOrDefaultAsync(q => q.Id == id)
            ?? throw new NotFoundException($"Question '{id}' was not found.");

        var isReferencedByExam = await _db.ExamQuestions.AnyAsync(eq => eq.QuestionId == id);
        if (isReferencedByExam)
        {
            throw new ConflictException("Cannot delete a question that is already attached to an examination.");
        }

        _db.Questions.Remove(question);
        await _db.SaveChangesAsync();
    }

    public static QuestionAdminDto MapToAdminDto(Question question) => new()
    {
        Id = question.Id,
        SubjectId = question.SubjectId,
        SubjectName = question.Subject?.Name ?? string.Empty,
        CreatedById = question.CreatedById,
        Text = question.Text,
        Difficulty = question.Difficulty.ToString(),
        Marks = question.Marks,
        Explanation = question.Explanation,
        CreatedAt = question.CreatedAt,
        UpdatedAt = question.UpdatedAt,
        Options = question.Options
            .OrderBy(o => o.OrderIndex)
            .Select(o => new QuestionOptionAdminDto
            {
                Id = o.Id,
                OptionText = o.Text,
                IsCorrect = o.IsCorrect,
                OrderIndex = o.OrderIndex
            })
            .ToList()
    };

    private static (string Text, DifficultyLevel Difficulty, int Marks, string? Explanation, List<QuestionOptionInputDto> Options)
        ValidateQuestionInput(
            string? rawText,
            string? rawDifficulty,
            int marks,
            string? rawExplanation,
            List<QuestionOptionInputDto>? rawOptions)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            throw new BadRequestException("Question text is required.");
        }

        var text = rawText.Trim();
        if (text.Length > 2000)
        {
            throw new BadRequestException("Question text must not exceed 2000 characters.");
        }

        if (marks <= 0)
        {
            throw new BadRequestException("Marks must be greater than 0.");
        }

        var difficulty = ParseDifficulty(rawDifficulty);

        string? explanation = null;
        if (!string.IsNullOrWhiteSpace(rawExplanation))
        {
            explanation = rawExplanation.Trim();
            if (explanation.Length > 2000)
            {
                throw new BadRequestException("Explanation must not exceed 2000 characters.");
            }
        }

        if (rawOptions is null || rawOptions.Count != 4)
        {
            throw new BadRequestException("An MCQ question must have exactly 4 options.");
        }

        var sanitizedOptions = new List<QuestionOptionInputDto>(4);
        foreach (var option in rawOptions)
        {
            if (option is null || string.IsNullOrWhiteSpace(option.OptionText))
            {
                throw new BadRequestException("All 4 options must have non-blank text.");
            }

            var optionText = option.OptionText.Trim();
            if (optionText.Length > 1000)
            {
                throw new BadRequestException("Option text must not exceed 1000 characters.");
            }

            sanitizedOptions.Add(new QuestionOptionInputDto
            {
                OptionText = optionText,
                IsCorrect = option.IsCorrect
            });
        }

        if (sanitizedOptions.Count(o => o.IsCorrect) != 1)
        {
            throw new BadRequestException("An MCQ question must have exactly 1 correct option.");
        }

        return (text, difficulty, marks, explanation, sanitizedOptions);
    }

    private static DifficultyLevel ParseDifficulty(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || int.TryParse(value.Trim(), out _)
            || !Enum.TryParse<DifficultyLevel>(value.Trim(), ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed))
        {
            throw new BadRequestException("Difficulty must be one of: Easy, Medium, Hard.");
        }

        return parsed;
    }
}
