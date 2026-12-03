namespace PlayOn.Services.Tests.Substitutes;

/// <summary>
/// A controllable clock. The services read <c>GetLocalNow().LocalDateTime</c> and <c>.DateTime</c>;
/// <c>LocalDateTime</c> converts using the machine's time zone, so the UTC instant is derived from the
/// wanted local time with that same zone. Both properties then return the wanted time on any machine.
/// </summary>
public sealed class TestTimeProvider : TimeProvider
{
    /// <summary>Default "now" used by the tests (a Friday at noon, far from any daylight-saving change).</summary>
    public static readonly DateTime DefaultLocalNow = new(2030, 6, 14, 12, 0, 0, DateTimeKind.Unspecified);

    private DateTimeOffset utcNow;

    public TestTimeProvider() : this(DefaultLocalNow)
    {
    }

    public TestTimeProvider(DateTime localNow)
    {
        SetLocalNow(localNow);
    }

    /// <summary>The current local date and time.</summary>
    public DateTime LocalNow { get; private set; }

    /// <summary>The current local date.</summary>
    public DateOnly Today => DateOnly.FromDateTime(LocalNow);

    public void SetLocalNow(DateTime localNow)
    {
        LocalNow = DateTime.SpecifyKind(localNow, DateTimeKind.Unspecified);

        var utc = TimeZoneInfo.ConvertTimeToUtc(LocalNow, TimeZoneInfo.Local);
        utcNow = new DateTimeOffset(utc, TimeSpan.Zero);
    }

    public void Advance(TimeSpan time) => SetLocalNow(LocalNow + time);

    /// <summary>Verifies GetUtcNow behavior.</summary>
    public override DateTimeOffset GetUtcNow() => utcNow;
}
