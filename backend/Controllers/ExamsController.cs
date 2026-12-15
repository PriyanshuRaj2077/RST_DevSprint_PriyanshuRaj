using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/exams")]
[Authorize(Roles = "Admin,Examiner")]
public class ExamsController : ControllerBase
{
    private readonly ExamService _examService;

    public ExamsController(ExamService examService)
    {
        _examService = examService;
    }

    [HttpGet]
    public async Task<ActionResult<List<ExamSummaryDto>>> GetAll()
    {
        var (userId, isAdmin) = GetCallerContext();
        var exams = await _examService.GetAllAsync(userId, isAdmin);
        return Ok(exams);
    }

    [HttpGet("students")]
    public async Task<ActionResult<List<StudentLookupDto>>> GetActiveStudents()
    {
        var students = await _examService.GetActiveStudentsAsync();
        return Ok(students);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ExamDetailDto>> GetById(Guid id)
    {
        var (userId, isAdmin) = GetCallerContext();
        var exam = await _examService.GetByIdAsync(id, userId, isAdmin);
        return Ok(exam);
    }

    [HttpPost]
    public async Task<ActionResult<ExamDetailDto>> Create([FromBody] CreateExamRequestDto request)
    {
        var (userId, _) = GetCallerContext();
        var created = await _examService.CreateAsync(request, userId);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ExamDetailDto>> Update(Guid id, [FromBody] UpdateExamRequestDto request)
    {
        var (userId, isAdmin) = GetCallerContext();
        var updated = await _examService.UpdateAsync(id, request, userId, isAdmin);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/publish")]
    public async Task<ActionResult<ExamSummaryDto>> TogglePublish(Guid id)
    {
        var (userId, isAdmin) = GetCallerContext();
        var updated = await _examService.TogglePublishAsync(id, userId, isAdmin);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/publish-results")]
    public async Task<ActionResult<ExamSummaryDto>> TogglePublishResults(Guid id)
    {
        var (userId, isAdmin) = GetCallerContext();
        var updated = await _examService.TogglePublishResultsAsync(id, userId, isAdmin);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/answer-review")]
    public async Task<ActionResult<ExamSummaryDto>> ToggleAnswerReview(Guid id)
    {
        var (userId, isAdmin) = GetCallerContext();
        var updated = await _examService.ToggleAnswerReviewAsync(id, userId, isAdmin);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/proctoring")]
    public async Task<ActionResult<ProctoringPolicyDto>> UpdateProctoring(
        Guid id,
        [FromBody] ProctoringPolicyDto request)
    {
        var (userId, isAdmin) = GetCallerContext();
        var updated = await _examService.UpdateProctoringAsync(id, request, userId, isAdmin);
        return Ok(updated);
    }

    [HttpPost("{id:guid}/assign")]
    public async Task<ActionResult<AssignStudentsResponseDto>> AssignStudents(
        Guid id,
        [FromBody] AssignStudentsRequestDto request)
    {
        var (userId, isAdmin) = GetCallerContext();
        var result = await _examService.AssignStudentsAsync(id, request, userId, isAdmin);
        return Ok(result);
    }

    private (Guid UserId, bool IsAdmin) GetCallerContext()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        return (userId, isAdmin);
    }
}
