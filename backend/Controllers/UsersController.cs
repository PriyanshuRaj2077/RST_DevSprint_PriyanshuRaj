using System.Security.Claims;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Services;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExamSphere.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public class UsersController : ControllerBase
{
    private readonly UserService _userService;

    public UsersController(UserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<ActionResult<List<UserResponseDto>>> GetAll()
    {
        var users = await _userService.GetAllUsersAsync();
        return Ok(users);
    }

    [HttpPost]
    public async Task<ActionResult<UserResponseDto>> Create([FromBody] CreateUserRequestDto request)
    {
        var created = await _userService.CreateUserAsync(request);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UserResponseDto>> Update(Guid id, [FromBody] UpdateUserRequestDto request)
    {
        var updated = await _userService.UpdateUserAsync(id, request);
        return Ok(updated);
    }

    [HttpPatch("{id:guid}/deactivate")]
    public async Task<ActionResult<UserResponseDto>> Deactivate(Guid id)
    {
        var currentAdminClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(currentAdminClaim, out var currentAdminId))
        {
            throw new UnauthorizedException("Invalid authentication token.");
        }

        var deactivated = await _userService.DeactivateUserAsync(id, currentAdminId);
        return Ok(deactivated);
    }
}
