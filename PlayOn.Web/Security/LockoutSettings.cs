namespace PlayOn.Web.Security;

/// <summary>
/// Account lockout settings, bound from the "Identity:Lockout" section of the app settings. Lockout
/// is on by default; the Development settings switch it off so that testing is not interrupted.
/// </summary>
public sealed class LockoutSettings
{
    /// <summary>The configuration section the settings are bound from.</summary>
    public const string SectionName = "Identity:Lockout";

    /// <summary>
    /// Gets or sets a value indicating whether failed sign-ins lock the account. When <c>false</c>,
    /// passwords can be tried without limit.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Gets or sets the number of failed sign-ins after which the account is locked.</summary>
    public int MaxFailedAccessAttempts { get; set; } = 5;

    /// <summary>Gets or sets how long, in minutes, a locked account stays locked.</summary>
    public int DefaultLockoutMinutes { get; set; } = 15;
}
