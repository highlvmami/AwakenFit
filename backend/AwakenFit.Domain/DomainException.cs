namespace AwakenFit.Domain;

/// <summary>Thrown when a domain rule is violated. The API maps it to HTTP 400.</summary>
public class DomainException(string message) : Exception(message);
