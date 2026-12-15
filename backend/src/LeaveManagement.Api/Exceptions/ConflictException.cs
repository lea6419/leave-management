namespace LeaveManagement.Api.Exceptions;

/// <summary>The request is valid but conflicts with the resource's current state. Mapped to 409.</summary>
public class ConflictException(string message) : Exception(message);
