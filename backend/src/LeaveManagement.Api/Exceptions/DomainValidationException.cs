namespace LeaveManagement.Api.Exceptions;

/// <summary>The request breaks a business rule (invalid dates, not enough balance). Mapped to 400.</summary>
public class DomainValidationException(string message) : Exception(message);
