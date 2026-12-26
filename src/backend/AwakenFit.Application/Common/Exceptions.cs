namespace AwakenFit.Application.Common;

/// <summary>Base for errors that map to a specific HTTP status and a stable machine-readable code.</summary>
public abstract class AppException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
    /// <summary>Extra machine-readable values for the client (e.g. a suspension's end and reason).</summary>
    public object? Details { get; init; }
}

public sealed class NotFoundException(string message = "Not found") : AppException("NOT_FOUND", message);
public sealed class ConflictException(string code, string message) : AppException(code, message);
public sealed class UnauthorizedAppException(string code, string message) : AppException(code, message);
public sealed class ForbiddenAppException(string code, string message) : AppException(code, message);
public sealed class ValidationAppException(string code, string message) : AppException(code, message);
public sealed class FeatureDisabledException(string feature)
    : AppException("FEATURE_DISABLED", $"Feature '{feature}' is disabled");
