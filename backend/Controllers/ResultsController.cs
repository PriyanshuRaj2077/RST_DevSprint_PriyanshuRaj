using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/results")]
public class ResultsController : ControllerBase
{
    private readonly ResultService _resultService;

    public ResultsController(ResultService resultService)
    {
        _resultService = resultService;
    }

    [HttpGet("my")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<List<StudentMyResultDto>>> GetMyResults()
    {
        var userId = GetCurrentUserId();
        var results = await _resultService.GetMyResultsAsync(userId);
        return Ok(results);
    }

    [HttpGet("my/{examId:guid}")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<StudentResultDetailDto>> GetMyResultDetail(Guid examId)
    {
        var userId = GetCurrentUserId();
        var detail = await _resultService.GetMyResultDetailAsync(examId, userId);
        return Ok(detail);
    }

    [HttpGet("exam/{examId:guid}")]
    [Authorize(Roles = "Admin,Examiner")]
    public async Task<ActionResult<ExamResultsReportDto>> GetExamResults(Guid examId)
    {
        var userId = GetCurrentUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        var report = await _resultService.GetExamResultsAsync(examId, userId, isAdmin);
        return Ok(report);
    }

    private Guid GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        return userId;
    }
}
