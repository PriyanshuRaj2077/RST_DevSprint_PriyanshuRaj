using System.Net.Mail;
using ExamSphere.Api.Data;
using ExamSphere.Api.DTOs;
using ExamSphere.Api.Models;
using ExamSphere.Api.Services.Exceptions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExamSphere.Api.Services;

public class UserService
{
    private readonly AppDbContext _db;
    private readonly PasswordHasher<User> _passwordHasher = new();

    public UserService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<UserResponseDto>> GetAllUsersAsync()
    {
        return await _db.Users
            .AsNoTracking()
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new UserResponseDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Role = u.Role.ToString(),
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt,
                UpdatedAt = u.UpdatedAt
            })
            .ToListAsync();
    }

    public async Task<UserResponseDto> CreateUserAsync(CreateUserRequestDto request)
    {
        var fullName = ValidateFullName(request.FullName);
        var normalizedEmail = ValidateAndNormalizeEmail(request.Email);
        ValidatePassword(request.Password);
        var role = ParseUserRole(request.Role);

        var emailExists = await _db.Users
            .AnyAsync(u => u.Email.ToLower() == normalizedEmail);

        if (emailExists)
        {
            throw new ConflictException($"A user with email '{normalizedEmail}' already exists.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Email = normalizedEmail,
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        return MapToResponseDto(user);
    }

    public async Task<UserResponseDto> UpdateUserAsync(Guid id, UpdateUserRequestDto request)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        var fullName = ValidateFullName(request.FullName);
        var role = ParseUserRole(request.Role);

        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            ValidatePassword(request.Password);
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        }

        user.FullName = fullName;
        user.Role = role;
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToResponseDto(user);
    }

    public async Task<UserResponseDto> DeactivateUserAsync(Guid id, Guid currentAdminId)
    {
        if (id == currentAdminId)
        {
            throw new BadRequestException("Administrators cannot deactivate their own account.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException($"User '{id}' was not found.");

        user.IsActive = false;
        user.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        return MapToResponseDto(user);
    }

    internal static string ValidateFullName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            throw new BadRequestException("Full name is required.");
        }

        var trimmed = fullName.Trim();
        if (trimmed.Length > 150)
        {
            throw new BadRequestException("Full name must not exceed 150 characters.");
        }

        return trimmed;
    }

    internal static string ValidateAndNormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new BadRequestException("Email is required.");
        }

        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > 255 || !MailAddress.TryCreate(normalized, out var parsed) || parsed.Address != normalized)
        {
            throw new BadRequestException("A valid email address is required.");
        }

        return normalized;
    }

    internal static void ValidatePassword(string? password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
        {
            throw new BadRequestException("Password must be at least 6 characters long.");
        }
    }

    private static UserRole ParseUserRole(string? roleValue)
    {
        if (string.IsNullOrWhiteSpace(roleValue)
            || int.TryParse(roleValue.Trim(), out _)
            || !Enum.TryParse<UserRole>(roleValue.Trim(), ignoreCase: true, out var parsed)
            || !Enum.IsDefined(parsed))
        {
            throw new BadRequestException("Role must be one of: Admin, Examiner, Student.");
        }

        return parsed;
    }

    private static UserResponseDto MapToResponseDto(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role.ToString(),
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        UpdatedAt = user.UpdatedAt
    };
}
