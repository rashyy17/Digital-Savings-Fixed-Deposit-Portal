using System.Diagnostics.CodeAnalysis;

namespace Bank.Api.Domain;

/// <summary>
/// Rules for new passwords (admin-created customers and password changes).
/// Existing passwords are not re-checked at login, so older accounts can still sign in.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 256;

    public const string Requirements =
        "Use 12–256 characters with at least one uppercase letter, one lowercase letter, one number and one special character.";

    public static bool IsValid([NotNullWhen(true)] string? password)
        => password is not null
           && password.Length >= MinLength
           && password.Length <= MaxLength
           && !string.IsNullOrWhiteSpace(password)
           && password.Any(char.IsUpper)
           && password.Any(char.IsLower)
           && password.Any(char.IsDigit)
           && password.Any(c => !char.IsLetterOrDigit(c));
}
