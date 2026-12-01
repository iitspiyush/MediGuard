namespace MediGuard.Application;

/// <summary>Looks up display names for user ids stored on records (requesters, reviewers).</summary>
public interface IUserDirectory
{
    Task<IReadOnlyDictionary<string, string>> GetDisplayNamesAsync(IEnumerable<string> userIds, CancellationToken cancellationToken = default);
}
