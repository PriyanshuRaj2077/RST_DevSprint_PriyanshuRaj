using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class ExamService
{
    private readonly AppDbContext _db;

    public ExamService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<ExamSummaryDto>> GetAllAsync(Guid currentUserId, bool isAdmin)
    {
        var query = _db.Examinations
            .AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.ExamQuestions)
            .Include(e => e.Assignments)
            .AsQueryable();

        if (!isAdmin)
        {
            query = query.Where(e => e.CreatedById == currentUserId);
        }

        var exams = await query
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync();

        var now = DateTime.UtcNow;
        return exams.Select(e => MapToSummaryDto(e, now)).ToList();
    }

    public async Task<ExamDetailDto> GetByIdAsync(Guid id, Guid currentUserId, bool isAdmin)
    {
        var exam = await LoadExamDetailAsync(id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);
        return MapToDetailDto(exam, DateTime.UtcNow);
    }

    public async Task<ExamDetailDto> CreateAsync(CreateExamRequestDto request, Guid currentUserId)
    {
        var validated = await ValidateExamInputAsync(
            request.Title,
            request.Description,
            request.SubjectId,
            request.ScheduledStartUtc,
            request.ScheduledEndUtc,
            request.DurationMinutes,
            request.PassingMarks,
            request.QuestionIds);

        var proctoring = ResolveProctoringSettings(request.ProctoringPolicy);

        var examId = Guid.NewGuid();
        var exam = new Examination
        {
            Id = examId,
            Title = validated.Title,
            Description = validated.Description,
            SubjectId = validated.SubjectId,
            CreatedById = currentUserId,
            StartTimeUtc = validated.StartUtc,
            EndTimeUtc = validated.EndUtc,
            DurationMinutes = validated.DurationMinutes,
            TotalMarks = validated.TotalMarks,
            PassingMarks = validated.PassingMarks,
            IsPublished = false,
            ResultsPublished = request.ResultsPublished,
            AllowAnswerReview = request.AllowAnswerReview,
            StrictnessLevel = proctoring.StrictnessLevel,
            EnableCameraMonitoring = proctoring.EnableCameraMonitoring,
            RequireCameraToStart = proctoring.RequireCameraToStart,
            FullscreenPolicy = proctoring.FullscreenPolicy,
            TrackTabSwitch = proctoring.TrackTabSwitch,
            BlockCopyPaste = proctoring.BlockCopyPaste,
            MaxViolationsBeforeAutoSubmit = proctoring.MaxViolationsBeforeAutoSubmit,
            CreatedAt = DateTime.UtcNow
        };

        _db.Examinations.Add(exam);

        for (var i = 0; i < validated.OrderedQuestionIds.Count; i++)
        {
            _db.ExamQuestions.Add(new ExamQuestion
            {
                ExamId = examId,
                QuestionId = validated.OrderedQuestionIds[i],
                OrderIndex = i + 1
            });
        }

        await _db.SaveChangesAsync();

        var created = await LoadExamDetailAsync(examId)
            ?? throw new InvalidOperationException("Failed to reload created examination.");
        return MapToDetailDto(created, DateTime.UtcNow);
    }

    public async Task<ExamDetailDto> UpdateAsync(Guid id, UpdateExamRequestDto request, Guid currentUserId, bool isAdmin)
    {
        var exam = await _db.Examinations
            .Include(e => e.ExamQuestions)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);

        var validated = await ValidateExamInputAsync(
            request.Title,
            request.Description,
            request.SubjectId,
            request.ScheduledStartUtc,
            request.ScheduledEndUtc,
            request.DurationMinutes,
            request.PassingMarks,
            request.QuestionIds);

        var hasAttempts = await _db.ExamAttempts
            .AsNoTracking()
            .AnyAsync(a => a.ExamId == id);

        if (hasAttempts)
        {
            var existingQuestionIds = exam.ExamQuestions
                .OrderBy(eq => eq.OrderIndex)
                .Select(eq => eq.QuestionId)
                .ToList();

            var questionsChanged = exam.SubjectId != validated.SubjectId
                || !existingQuestionIds.SequenceEqual(validated.OrderedQuestionIds);

            if (questionsChanged)
            {
                throw new ConflictException(
                    "Cannot change the subject or question list after students have started attempting this examination.");
            }
        }

        exam.Title = validated.Title;
        exam.Description = validated.Description;
        exam.SubjectId = validated.SubjectId;
        exam.StartTimeUtc = validated.StartUtc;
        exam.EndTimeUtc = validated.EndUtc;
        exam.DurationMinutes = validated.DurationMinutes;
        exam.TotalMarks = validated.TotalMarks;
        exam.PassingMarks = validated.PassingMarks;
        exam.ResultsPublished = request.ResultsPublished;
        exam.AllowAnswerReview = request.AllowAnswerReview;
        if (request.ProctoringPolicy is not null)
        {
            var proctoring = ResolveProctoringSettings(request.ProctoringPolicy);
            exam.StrictnessLevel = proctoring.StrictnessLevel;
            exam.EnableCameraMonitoring = proctoring.EnableCameraMonitoring;
            exam.RequireCameraToStart = proctoring.RequireCameraToStart;
            exam.FullscreenPolicy = proctoring.FullscreenPolicy;
            exam.TrackTabSwitch = proctoring.TrackTabSwitch;
            exam.BlockCopyPaste = proctoring.BlockCopyPaste;
            exam.MaxViolationsBeforeAutoSubmit = proctoring.MaxViolationsBeforeAutoSubmit;
        }
        exam.UpdatedAt = DateTime.UtcNow;

        _db.ExamQuestions.RemoveRange(exam.ExamQuestions);
        for (var i = 0; i < validated.OrderedQuestionIds.Count; i++)
        {
            _db.ExamQuestions.Add(new ExamQuestion
            {
                ExamId = exam.Id,
                QuestionId = validated.OrderedQuestionIds[i],
                OrderIndex = i + 1
            });
        }

        await _db.SaveChangesAsync();

        var updated = await LoadExamDetailAsync(id)
            ?? throw new InvalidOperationException("Failed to reload updated examination.");
        return MapToDetailDto(updated, DateTime.UtcNow);
    }

    public async Task<ExamSummaryDto> TogglePublishAsync(Guid id, Guid currentUserId, bool isAdmin)
    {
        var exam = await _db.Examinations
            .Include(e => e.Subject)
            .Include(e => e.ExamQuestions)
            .Include(e => e.Assignments)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);

        if (!exam.IsPublished && exam.ExamQuestions.Count == 0)
        {
            throw new BadRequestException("Cannot publish an examination that has no questions.");
        }

        exam.IsPublished = !exam.IsPublished;
        exam.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return MapToSummaryDto(exam, DateTime.UtcNow);
    }

    public async Task<ExamSummaryDto> TogglePublishResultsAsync(Guid id, Guid currentUserId, bool isAdmin)
    {
        var exam = await _db.Examinations
            .Include(e => e.Subject)
            .Include(e => e.ExamQuestions)
            .Include(e => e.Assignments)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);

        exam.ResultsPublished = !exam.ResultsPublished;
        exam.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return MapToSummaryDto(exam, DateTime.UtcNow);
    }

    public async Task<ExamSummaryDto> ToggleAnswerReviewAsync(Guid id, Guid currentUserId, bool isAdmin)
    {
        var exam = await _db.Examinations
            .Include(e => e.Subject)
            .Include(e => e.ExamQuestions)
            .Include(e => e.Assignments)
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);

        exam.AllowAnswerReview = !exam.AllowAnswerReview;
        exam.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return MapToSummaryDto(exam, DateTime.UtcNow);
    }

    public async Task<ProctoringPolicyDto> UpdateProctoringAsync(
        Guid id,
        ProctoringPolicyDto request,
        Guid currentUserId,
        bool isAdmin)
    {
        var exam = await _db.Examinations
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);

        var proctoring = ResolveProctoringSettings(request);
        exam.StrictnessLevel = proctoring.StrictnessLevel;
        exam.EnableCameraMonitoring = proctoring.EnableCameraMonitoring;
        exam.RequireCameraToStart = proctoring.RequireCameraToStart;
        exam.FullscreenPolicy = proctoring.FullscreenPolicy;
        exam.TrackTabSwitch = proctoring.TrackTabSwitch;
        exam.BlockCopyPaste = proctoring.BlockCopyPaste;
        exam.MaxViolationsBeforeAutoSubmit = proctoring.MaxViolationsBeforeAutoSubmit;
        exam.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapProctoringPolicy(exam);
    }

    public async Task<AssignStudentsResponseDto> AssignStudentsAsync(
        Guid id,
        AssignStudentsRequestDto request,
        Guid currentUserId,
        bool isAdmin)
    {
        var exam = await _db.Examinations
            .FirstOrDefaultAsync(e => e.Id == id)
            ?? throw new NotFoundException($"Examination '{id}' was not found.");

        EnsureExamAccess(exam, currentUserId, isAdmin);

        if (request.StudentIds is null || request.StudentIds.Count == 0)
        {
            throw new BadRequestException("At least one student ID is required.");
        }

        var distinctStudentIds = request.StudentIds.Distinct().ToList();
        var validStudentCount = await _db.Users
            .AsNoTracking()
            .CountAsync(u => distinctStudentIds.Contains(u.Id) && u.Role == UserRole.Student && u.IsActive);

        if (validStudentCount != distinctStudentIds.Count)
        {
            throw new BadRequestException("One or more provided IDs do not belong to active Student accounts.");
        }

        var existingStudentIds = await _db.ExamAssignments
            .AsNoTracking()
            .Where(a => a.ExamId == id)
            .Select(a => a.StudentId)
            .ToListAsync();

        var existingSet = existingStudentIds.ToHashSet();
        var newAssignments = distinctStudentIds
            .Where(studentId => !existingSet.Contains(studentId))
            .Select(studentId => new ExamAssignment
            {
                Id = Guid.NewGuid(),
                ExamId = id,
                StudentId = studentId,
                AssignedById = currentUserId,
                AssignedAt = DateTime.UtcNow
            })
            .ToList();

        if (newAssignments.Count > 0)
        {
            _db.ExamAssignments.AddRange(newAssignments);
            await _db.SaveChangesAsync();
        }

        return new AssignStudentsResponseDto
        {
            ExamId = id,
            NewlyAssignedCount = newAssignments.Count,
            TotalAssignedCount = existingSet.Count + newAssignments.Count
        };
    }

    public async Task<List<StudentLookupDto>> GetActiveStudentsAsync()
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Student && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new StudentLookupDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email
            })
            .ToListAsync();
    }

    private async Task<Examination?> LoadExamDetailAsync(Guid id)
    {
        return await _db.Examinations
            .AsNoTracking()
            .Include(e => e.Subject)
            .Include(e => e.ExamQuestions)
                .ThenInclude(eq => eq.Question)
                    .ThenInclude(q => q.Subject)
            .Include(e => e.ExamQuestions)
                .ThenInclude(eq => eq.Question)
                    .ThenInclude(q => q.Options)
            .Include(e => e.Assignments)
                .ThenInclude(a => a.Student)
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    private async Task<ValidatedExamInput> ValidateExamInputAsync(
        string? rawTitle,
        string? rawDescription,
        Guid subjectId,
        DateTime scheduledStartUtc,
        DateTime scheduledEndUtc,
        int? durationMinutes,
        int passingMarks,
        List<Guid>? questionIds)
    {
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            throw new BadRequestException("Examination title is required.");
        }

        var title = rawTitle.Trim();
        if (title.Length > 200)
        {
            throw new BadRequestException("Examination title must not exceed 200 characters.");
        }

        string? description = null;
        if (!string.IsNullOrWhiteSpace(rawDescription))
        {
            description = rawDescription.Trim();
            if (description.Length > 2000)
            {
                throw new BadRequestException("Examination description must not exceed 2000 characters.");
            }
        }

        var subjectExists = await _db.Subjects.AsNoTracking().AnyAsync(s => s.Id == subjectId);
        if (!subjectExists)
        {
            throw new NotFoundException($"Subject '{subjectId}' was not found.");
        }

        var startUtc = NormalizeToUtc(scheduledStartUtc);
        var endUtc = NormalizeToUtc(scheduledEndUtc);
        if (endUtc <= startUtc)
        {
            throw new BadRequestException("ScheduledEndUtc must be strictly after ScheduledStartUtc.");
        }

        if (durationMinutes.HasValue && durationMinutes.Value <= 0)
        {
            throw new BadRequestException("DurationMinutes must be greater than 0 when provided.");
        }

        var resolvedDuration = durationMinutes ?? (int)Math.Max(1, Math.Ceiling((endUtc - startUtc).TotalMinutes));

        if (questionIds is null || questionIds.Count == 0)
        {
            throw new BadRequestException("At least one question must be attached to the examination.");
        }

        var orderedDistinctIds = questionIds.Distinct().ToList();
        var questions = await _db.Questions
            .AsNoTracking()
            .Where(q => orderedDistinctIds.Contains(q.Id))
            .Select(q => new { q.Id, q.SubjectId, q.Marks })
            .ToListAsync();

        if (questions.Count != orderedDistinctIds.Count || questions.Any(q => q.SubjectId != subjectId))
        {
            throw new BadRequestException("All selected questions must exist and belong to the chosen subject.");
        }

        var totalMarks = questions.Sum(q => q.Marks);
        if (passingMarks < 0 || passingMarks > totalMarks)
        {
            throw new BadRequestException($"PassingMarks must be between 0 and {totalMarks}.");
        }

        return new ValidatedExamInput(
            title,
            description,
            subjectId,
            startUtc,
            endUtc,
            resolvedDuration,
            totalMarks,
            passingMarks,
            orderedDistinctIds);
    }

    private static void EnsureExamAccess(Examination exam, Guid currentUserId, bool isAdmin)
    {
        if (!isAdmin && exam.CreatedById != currentUserId)
        {
            throw new ForbiddenException("You do not have permission to access this examination.");
        }
    }

    private static DateTime NormalizeToUtc(DateTime dt) =>
        dt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            : dt.ToUniversalTime();

    private static string ComputeStatus(DateTime startUtc, DateTime endUtc, DateTime nowUtc)
    {
        if (nowUtc < startUtc)
        {
            return "Upcoming";
        }

        return nowUtc < endUtc ? "Active" : "Completed";
    }

    public static ProctoringPolicyDto MapProctoringPolicy(Examination exam) => new()
    {
        StrictnessLevel = exam.StrictnessLevel.ToString(),
        EnableCameraMonitoring = exam.EnableCameraMonitoring,
        RequireCameraToStart = exam.RequireCameraToStart,
        FullscreenPolicy = exam.FullscreenPolicy.ToString(),
        TrackTabSwitch = exam.TrackTabSwitch,
        BlockCopyPaste = exam.BlockCopyPaste,
        MaxViolationsBeforeAutoSubmit = exam.MaxViolationsBeforeAutoSubmit
    };

    private static ResolvedProctoringSettings ResolveProctoringSettings(ProctoringPolicyDto? input)
    {
        if (input is null)
        {
            return new ResolvedProctoringSettings(
                ExamStrictness.Standard,
                false,
                false,
                FullscreenPolicy.WarnOnly,
                true,
                true,
                null);
        }

        if (string.IsNullOrWhiteSpace(input.StrictnessLevel)
            || int.TryParse(input.StrictnessLevel.Trim(), out _)
            || !Enum.TryParse<ExamStrictness>(input.StrictnessLevel.Trim(), ignoreCase: true, out var strictness)
            || !Enum.IsDefined(strictness))
        {
            throw new BadRequestException("StrictnessLevel must be one of: Relaxed, Standard, Hardest, Custom.");
        }

        if (string.IsNullOrWhiteSpace(input.FullscreenPolicy)
            || int.TryParse(input.FullscreenPolicy.Trim(), out _)
            || !Enum.TryParse<FullscreenPolicy>(input.FullscreenPolicy.Trim(), ignoreCase: true, out var fsPolicy)
            || !Enum.IsDefined(fsPolicy))
        {
            throw new BadRequestException("FullscreenPolicy must be one of: Off, WarnOnly, HardLock.");
        }

        var enableCamera = input.EnableCameraMonitoring;
        var requireCamera = enableCamera && input.RequireCameraToStart;

        if (input.MaxViolationsBeforeAutoSubmit.HasValue
            && (input.MaxViolationsBeforeAutoSubmit.Value < 1 || input.MaxViolationsBeforeAutoSubmit.Value > 50))
        {
            throw new BadRequestException("MaxViolationsBeforeAutoSubmit must be between 1 and 50.");
        }

        return new ResolvedProctoringSettings(
            strictness,
            enableCamera,
            requireCamera,
            fsPolicy,
            input.TrackTabSwitch,
            input.BlockCopyPaste,
            input.MaxViolationsBeforeAutoSubmit);
    }

    private static ExamSummaryDto MapToSummaryDto(Examination exam, DateTime nowUtc) => new()
    {
        Id = exam.Id,
        Title = exam.Title,
        Description = exam.Description,
        SubjectId = exam.SubjectId,
        SubjectName = exam.Subject?.Name ?? string.Empty,
        CreatedById = exam.CreatedById,
        ScheduledStartUtc = exam.StartTimeUtc,
        ScheduledEndUtc = exam.EndTimeUtc,
        DurationMinutes = exam.DurationMinutes,
        TotalMarks = exam.TotalMarks,
        PassingMarks = exam.PassingMarks,
        IsPublished = exam.IsPublished,
        ResultsPublished = exam.ResultsPublished,
        AllowAnswerReview = exam.AllowAnswerReview,
        QuestionCount = exam.ExamQuestions.Count,
        AssignedStudentCount = exam.Assignments.Count,
        Status = ComputeStatus(exam.StartTimeUtc, exam.EndTimeUtc, nowUtc),
        ProctoringPolicy = MapProctoringPolicy(exam),
        CreatedAt = exam.CreatedAt,
        UpdatedAt = exam.UpdatedAt
    };

    private static ExamDetailDto MapToDetailDto(Examination exam, DateTime nowUtc) => new()
    {
        Id = exam.Id,
        Title = exam.Title,
        Description = exam.Description,
        SubjectId = exam.SubjectId,
        SubjectName = exam.Subject?.Name ?? string.Empty,
        CreatedById = exam.CreatedById,
        ScheduledStartUtc = exam.StartTimeUtc,
        ScheduledEndUtc = exam.EndTimeUtc,
        DurationMinutes = exam.DurationMinutes,
        TotalMarks = exam.TotalMarks,
        PassingMarks = exam.PassingMarks,
        IsPublished = exam.IsPublished,
        ResultsPublished = exam.ResultsPublished,
        AllowAnswerReview = exam.AllowAnswerReview,
        QuestionCount = exam.ExamQuestions.Count,
        AssignedStudentCount = exam.Assignments.Count,
        Status = ComputeStatus(exam.StartTimeUtc, exam.EndTimeUtc, nowUtc),
        ProctoringPolicy = MapProctoringPolicy(exam),
        CreatedAt = exam.CreatedAt,
        UpdatedAt = exam.UpdatedAt,
        Questions = exam.ExamQuestions
            .OrderBy(eq => eq.OrderIndex)
            .Select(eq => QuestionService.MapToAdminDto(eq.Question))
            .ToList(),
        AssignedStudents = exam.Assignments
            .OrderBy(a => a.Student.FullName)
            .Select(a => new AssignedStudentDto
            {
                Id = a.StudentId,
                FullName = a.Student.FullName,
                Email = a.Student.Email,
                AssignedAt = a.AssignedAt
            })
            .ToList()
    };

    private sealed record ResolvedProctoringSettings(
        ExamStrictness StrictnessLevel,
        bool EnableCameraMonitoring,
        bool RequireCameraToStart,
        FullscreenPolicy FullscreenPolicy,
        bool TrackTabSwitch,
        bool BlockCopyPaste,
        int? MaxViolationsBeforeAutoSubmit);

    private sealed record ValidatedExamInput(
        string Title,
        string? Description,
        Guid SubjectId,
        DateTime StartUtc,
        DateTime EndUtc,
        int DurationMinutes,
        int TotalMarks,
        int PassingMarks,
        List<Guid> OrderedQuestionIds);
}
