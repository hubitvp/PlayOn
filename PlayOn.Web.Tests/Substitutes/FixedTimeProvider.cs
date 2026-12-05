namespace PlayOn.Web.Tests.Helpers;

/// <summary>
/// A <see cref="TimeProvider"/> that always returns the same instant and reports
/// the given time zone as its local time zone (UTC by default).
/// </summary>
internal sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset utcNow;

    private readonly TimeZoneInfo timeZone;

    internal FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo? timeZone = null)
    {
        this.utcNow = utcNow.ToUniversalTime();
        this.timeZone = timeZone ?? TimeZoneInfo.Utc;
    }

    public override DateTimeOffset GetUtcNow() => utcNow;

    public override TimeZoneInfo LocalTimeZone => timeZone;
}
