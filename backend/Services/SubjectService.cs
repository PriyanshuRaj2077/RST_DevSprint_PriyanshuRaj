using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class SubjectService
{
    private readonly AppDbContext _db;

    public SubjectService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<SubjectResponseDto>> GetAllAsync()
    {
        return await _db.Subjects
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .Select(s => new SubjectResponseDto
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                CreatedById = s.CreatedById,
                CreatedAt = s.CreatedAt,
                QuestionCount = s.Questions.Count,
                ExamCount = s.Examinations.Count
            })
            .ToListAsync();
    }

    public async Task<SubjectResponseDto> CreateAsync(CreateSubjectRequestDto request, Guid currentUserId)
    {
        var name = ValidateName(request.Name);
        var description = ValidateDescription(request.Description);
        var normalizedLower = name.ToLowerInvariant();

        var exists = await _db.Subjects.AnyAsync(s => s.Name.ToLower() == normalizedLower);
        if (exists)
        {
            throw new ConflictException($"A subject named '{name}' already exists.");
        }

        var subject = new Subject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            CreatedById = currentUserId,
            CreatedAt = DateTime.UtcNow
        };

        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();

        return new SubjectResponseDto
        {
            Id = subject.Id,
            Name = subject.Name,
            Description = subject.Description,
            CreatedById = subject.CreatedById,
            CreatedAt = subject.CreatedAt,
            QuestionCount = 0,
            ExamCount = 0
        };
    }

    public async Task<SubjectResponseDto> UpdateAsync(Guid id, UpdateSubjectRequestDto request)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == id)
            ?? throw new NotFoundException($"Subject '{id}' was not found.");

        var name = ValidateName(request.Name);
        var description = ValidateDescription(request.Description);
        var normalizedLower = name.ToLowerInvariant();

        var duplicateExists = await _db.Subjects
            .AnyAsync(s => s.Id != id && s.Name.ToLower() == normalizedLower);
        if (duplicateExists)
        {
            throw new ConflictException($"A subject named '{name}' already exists.");
        }

        subject.Name = name;
        subject.Description = description;
        await _db.SaveChangesAsync();

        var questionCount = await _db.Questions.CountAsync(q => q.SubjectId == id);
        var examCount = await _db.Examinations.CountAsync(e => e.SubjectId == id);

        return new SubjectResponseDto
        {
            Id = subject.Id,
            Name = subject.Name,
            Description = subject.Description,
            CreatedById = subject.CreatedById,
            CreatedAt = subject.CreatedAt,
            QuestionCount = questionCount,
            ExamCount = examCount
        };
    }

    public async Task DeleteAsync(Guid id)
    {
        var subject = await _db.Subjects.FirstOrDefaultAsync(s => s.Id == id)
            ?? throw new NotFoundException($"Subject '{id}' was not found.");

        var hasQuestions = await _db.Questions.AnyAsync(q => q.SubjectId == id);
        var hasExaminations = await _db.Examinations.AnyAsync(e => e.SubjectId == id);
        if (hasQuestions || hasExaminations)
        {
            throw new ConflictException("Cannot delete a subject referenced by existing questions or examinations.");
        }

        _db.Subjects.Remove(subject);
        await _db.SaveChangesAsync();
    }

    private static string ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new BadRequestException("Subject name is required.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > 150)
        {
            throw new BadRequestException("Subject name must not exceed 150 characters.");
        }

        return trimmed;
    }

    private static string? ValidateDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return null;
        }

        var trimmed = description.Trim();
        if (trimmed.Length > 500)
        {
            throw new BadRequestException("Subject description must not exceed 500 characters.");
        }

        return trimmed;
    }
}
