using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/attempts")]
[Authorize(Roles = "Student")]
public class AttemptsController : ControllerBase
{
    private readonly AttemptService _attemptService;

    public AttemptsController(AttemptService attemptService)
    {
        _attemptService = attemptService;
    }

    [HttpPost("start/{examId:guid}")]
    public async Task<ActionResult<AttemptStateDto>> Start(Guid examId)
    {
        var studentId = GetCurrentStudentId();
        var state = await _attemptService.StartOrResumeAttemptAsync(examId, studentId);
        return Ok(state);
    }

    [HttpGet("{attemptId:guid}/state")]
    public async Task<ActionResult<AttemptStateDto>> GetState(Guid attemptId)
    {
        var studentId = GetCurrentStudentId();
        var state = await _attemptService.GetAttemptStateAsync(attemptId, studentId);
        return Ok(state);
    }

    [HttpPut("{attemptId:guid}/answers")]
    public async Task<ActionResult<SaveAnswerResponseDto>> SaveAnswer(
        Guid attemptId,
        [FromBody] SaveAnswerRequestDto request)
    {
        var studentId = GetCurrentStudentId();
        var saved = await _attemptService.SaveAnswerAsync(attemptId, studentId, request);
        return Ok(saved);
    }

    [HttpPost("{attemptId:guid}/submit")]
    public async Task<ActionResult<SubmitAttemptResponseDto>> Submit(Guid attemptId)
    {
        var studentId = GetCurrentStudentId();
        var submitted = await _attemptService.SubmitAttemptAsync(attemptId, studentId);
        return Ok(submitted);
    }

    private Guid GetCurrentStudentId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var studentId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        return studentId;
    }
}
