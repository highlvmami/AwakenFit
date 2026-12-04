namespace AwakenFit.Domain;

/// <summary>
/// Thrown when a domain rule is violated. The API maps it to HTTP 400 with <see cref="Code"/>
/// (a stable code the client translates; generic rules use DOMAIN_RULE and show the message).
/// </summary>
public class DomainException(string message, string code = "DOMAIN_RULE") : Exception(message)
{
    public string Code { get; } = code;
}
