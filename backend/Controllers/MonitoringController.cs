using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/monitoring")]
public class MonitoringController : ControllerBase
{
    private readonly MonitoringService _monitoringService;

    public MonitoringController(MonitoringService monitoringService)
    {
        _monitoringService = monitoringService;
    }

    [HttpPost("events")]
    [Authorize(Roles = "Student")]
    public async Task<ActionResult<MonitoringEventResponseDto>> LogEvent(
        [FromBody] CreateMonitoringEventRequestDto request)
    {
        var studentId = GetCurrentUserId();
        var created = await _monitoringService.LogEventAsync(request, studentId);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet("exam/{examId:guid}")]
    [Authorize(Roles = "Admin,Examiner")]
    public async Task<ActionResult<ExamMonitoringReportDto>> GetExamMonitoring(Guid examId)
    {
        var userId = GetCurrentUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        var report = await _monitoringService.GetExamMonitoringAsync(examId, userId, isAdmin);
        return Ok(report);
    }

    [HttpGet("exam/{examId:guid}/student/{studentId:guid}")]
    [Authorize(Roles = "Admin,Examiner")]
    public async Task<ActionResult<StudentExamMonitoringDetailDto>> GetStudentMonitoring(
        Guid examId,
        Guid studentId)
    {
        var userId = GetCurrentUserId();
        var isAdmin = User.IsInRole(nameof(UserRole.Admin));
        var detail = await _monitoringService.GetStudentMonitoringAsync(examId, studentId, userId, isAdmin);
        return Ok(detail);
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
