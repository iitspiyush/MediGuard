namespace MediGuard.Application;

public class ConcurrencyConflictException(string message) : Exception(message);
