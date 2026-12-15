using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/questions")]
[Authorize(Roles = "Admin,Examiner")]
public class QuestionsController : ControllerBase
{
    private readonly QuestionService _questionService;

    public QuestionsController(QuestionService questionService)
    {
        _questionService = questionService;
    }

    [HttpGet]
    public async Task<ActionResult<List<QuestionAdminDto>>> GetAll(
        [FromQuery] Guid? subjectId,
        [FromQuery] string? difficulty)
    {
        var questions = await _questionService.GetAllAsync(subjectId, difficulty);
        return Ok(questions);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<QuestionAdminDto>> GetById(Guid id)
    {
        var question = await _questionService.GetByIdAsync(id);
        return Ok(question);
    }

    [HttpPost]
    public async Task<ActionResult<QuestionAdminDto>> Create([FromBody] CreateQuestionRequestDto request)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        var created = await _questionService.CreateAsync(request, userId);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<QuestionAdminDto>> Update(Guid id, [FromBody] UpdateQuestionRequestDto request)
    {
        var updated = await _questionService.UpdateAsync(id, request);
        return Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _questionService.DeleteAsync(id);
        return NoContent();
    }
}
