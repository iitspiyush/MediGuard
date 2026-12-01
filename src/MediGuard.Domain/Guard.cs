namespace MediGuard.Domain;

internal static class Guard
{
    public static string Required(string? value, int maxLength, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A value is required.", parameterName);

        return Length(value.Trim(), maxLength, parameterName);
    }

    public static string? Optional(string? value, int maxLength, string parameterName) =>
        string.IsNullOrWhiteSpace(value) ? null : Length(value.Trim(), maxLength, parameterName);

    private static string Length(string value, int maxLength, string parameterName) =>
        value.Length <= maxLength
            ? value
            : throw new ArgumentException($"Must be at most {maxLength} characters.", parameterName);
}
