namespace MediGuard.Application;

/// <summary>A request that breaks a business rule the user can correct, e.g. dismissing a pair without a reason.</summary>
public class RequestValidationException(string message) : Exception(message);
