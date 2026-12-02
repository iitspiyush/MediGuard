namespace MediGuard.Web.Infrastructure;

public static class RateLimits
{
    /// <summary>Applied to the login form and the API token endpoint.</summary>
    public const string SignIn = nameof(SignIn);
}
