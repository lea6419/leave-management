namespace LeaveManagement.Api.Exceptions;

/// <summary>The requested resource does not exist. Mapped to 404.</summary>
public class NotFoundException(string message) : Exception(message);
