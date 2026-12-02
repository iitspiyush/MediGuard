namespace MediGuard.Application;

/// <summary>
/// The record was changed by someone else after the caller last saw it. The caller should
/// look at the current state and try again; nothing was saved.
/// </summary>
public class ConcurrencyConflictException(string message) : Exception(message);
