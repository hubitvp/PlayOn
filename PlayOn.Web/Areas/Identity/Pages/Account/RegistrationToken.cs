using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;
using System.Text.Json;

namespace PlayOn.Web.Areas.Identity.Pages.Account;

/// <summary>Credentials entered on the first registration step, held until the profile step is completed.</summary>
public record PendingRegistration(string Email, string Password);

/// <summary>
/// Encrypts the pending registration into a short-lived, tamper-proof token so the
/// password is never stored in the database or sent to the browser in clear text.
/// </summary>
public static class RegistrationTokenProtector
{
    private const string Purpose = "PlayOn.Registration.v1";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Serializes and encrypts the pending registration into a token that stays valid for 30
    /// minutes.
    /// </summary>
    public static string Protect(IDataProtectionProvider provider, PendingRegistration pending)
    {
        var protector = provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();
        return protector.Protect(JsonSerializer.Serialize(pending), Lifetime);
    }

    /// <summary>
    /// Decrypts a token created by <see cref="Protect"/>. Returns <c>null</c> when the token is
    /// empty, tampered with, malformed or expired.
    /// </summary>
    public static PendingRegistration? Unprotect(IDataProtectionProvider provider, string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var protector = provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();
            return JsonSerializer.Deserialize<PendingRegistration>(protector.Unprotect(token));
        }
        catch (CryptographicException)
        {
            // Tampered, malformed or expired token.
            return null;
        }
    }
}
