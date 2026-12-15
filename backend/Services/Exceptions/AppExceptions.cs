namespace ExamSphere.Api.Services.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public object? Errors { get; }

    protected AppException(string message, int statusCode, object? errors = null)
        : base(message)
    {
        StatusCode = statusCode;
        Errors = errors;
    }
}

public class BadRequestException : AppException
{
    public BadRequestException(string message, object? errors = null)
        : base(message, StatusCodes.Status400BadRequest, errors)
    {
    }
}

public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = "Unauthorized.")
        : base(message, StatusCodes.Status401Unauthorized)
    {
    }
}

public class ForbiddenException : AppException
{
    public ForbiddenException(string message = "Forbidden.")
        : base(message, StatusCodes.Status403Forbidden)
    {
    }
}

public class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(message, StatusCodes.Status404NotFound)
    {
    }
}

public class ConflictException : AppException
{
    public ConflictException(string message)
        : base(message, StatusCodes.Status409Conflict)
    {
    }
}
