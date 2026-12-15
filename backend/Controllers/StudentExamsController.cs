using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/student/exams")]
[Authorize(Roles = "Student")]
public class StudentExamsController : ControllerBase
{
    private readonly AttemptService _attemptService;

    public StudentExamsController(AttemptService attemptService)
    {
        _attemptService = attemptService;
    }

    [HttpGet]
    public async Task<ActionResult<List<StudentExamListItemDto>>> GetAssignedExams()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var studentId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        var exams = await _attemptService.GetStudentExamsAsync(studentId);
        return Ok(exams);
    }
}
