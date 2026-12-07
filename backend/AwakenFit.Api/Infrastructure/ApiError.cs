namespace AwakenFit.Api.Infrastructure;

/// <summary>Uniform error body. <see cref="Code"/> is stable and translated by the client (i18n "errors.*").</summary>
public sealed record ApiError(string Code, string Message, string? TraceId = null, object? Details = null);
