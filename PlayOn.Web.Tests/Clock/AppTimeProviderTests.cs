using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PlayOn.Web.Clock;

namespace PlayOn.Web.Tests.Clock;

/// <summary>
/// Unit tests for <see cref="AppTimeProvider"/> covering clock modes, time zones, time manipulation, freeze/resume, and resets.
/// </summary>
[TestClass]
public class AppTimeProviderTests
{
    /// <summary>
    /// Time zone identifier for Coordinated Universal Time.
    /// </summary>
    private const string Utc = "UTC";

    /// <summary>
    /// Time zone identifier for Tokyo (UTC+9, no daylight saving time).
    /// </summary>
    private const string Tokyo = "Asia/Tokyo"; // UTC+9, no DST

    /// <summary>
    /// Default start wall-clock timestamp used in clock configuration tests.
    /// </summary>
    private static readonly DateTime StartAt = new(2026, 10, 1, 7, 0, 0);

    /// <summary>
    /// Expected UTC representation of <see cref="StartAt"/> in UTC.
    /// </summary>
    private static readonly DateTimeOffset StartUtc = new(2026, 10, 1, 7, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Simulated baseline real time used to initialize the fake underlying clock.
    /// </summary>
    private static readonly DateTimeOffset RealNow = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Fake underlying time provider used to advance simulated real time deterministically.
    /// </summary>
    private FakeTimeProvider real = null!;

    /// <summary>
    /// Initializes a fresh <see cref="FakeTimeProvider"/> before each test.
    /// </summary>
    [TestInitialize]
    public void Setup() => real = new FakeTimeProvider(RealNow);

    /// <summary>
    /// Creates an <see cref="AppTimeProvider"/> instance configured with the specified clock options and test clock.
    /// </summary>
    /// <param name="mode">The clock operating mode.</param>
    /// <param name="startAt">Optional starting wall-clock time.</param>
    /// <param name="timeZoneId">Optional time zone identifier.</param>
    /// <returns>A configured <see cref="AppTimeProvider"/> instance.</returns>
    private AppTimeProvider Create(ClockMode mode, DateTime? startAt = null, string? timeZoneId = Utc)
    {
        return new AppTimeProvider(
            new ClockOptions
            {
                Mode = mode,
                StartAt = startAt,
                TimeZoneId = timeZoneId
            },
            real);
    }

    // ---------- construction ----------

    /// <summary>
    /// Verifies that constructing <see cref="AppTimeProvider"/> with default options uses the system clock and is not frozen.
    /// </summary>
    [TestMethod]
    public void PublicConstructor_WithDefaultOptions_UsesSystemClock()
    {
        var provider = new AppTimeProvider(Options.Create(new ClockOptions()));

        var difference = provider.GetUtcNow() - DateTimeOffset.UtcNow;

        Assert.IsTrue(Math.Abs(difference.TotalSeconds) < 5);
        Assert.IsFalse(provider.IsFrozen);
    }

    /// <summary>
    /// Verifies that <see cref="ClockMode.System"/> tracks the underlying clock as time advances.
    /// </summary>
    [TestMethod]
    public void SystemMode_FollowsRealTime()
    {
        var provider = Create(ClockMode.System);

        Assert.AreEqual(RealNow, provider.GetUtcNow());

        real.Advance(TimeSpan.FromHours(1));

        Assert.AreEqual(RealNow.AddHours(1), provider.GetUtcNow());
        Assert.IsFalse(provider.IsFrozen);
    }

    /// <summary>
    /// Verifies that <see cref="ClockMode.Fixed"/> freezes time at <see cref="StartAt"/> and ignores advances to the underlying clock.
    /// </summary>
    [TestMethod]
    public void FixedMode_IsFrozenAtStartAt()
    {
        var provider = Create(ClockMode.Fixed, StartAt);

        Assert.IsTrue(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());

        real.Advance(TimeSpan.FromDays(5));

        Assert.AreEqual(StartUtc, provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="ClockMode.Offset"/> starts at <see cref="StartAt"/> and continues advancing with the underlying clock.
    /// </summary>
    [TestMethod]
    public void OffsetMode_StartsAtStartAtThenKeepsTicking()
    {
        var provider = Create(ClockMode.Offset, StartAt);

        Assert.IsFalse(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());

        real.Advance(TimeSpan.FromMinutes(30));

        Assert.AreEqual(StartUtc.AddMinutes(30), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="ClockMode.Fixed"/> and <see cref="ClockMode.Offset"/> throw when <c>StartAt</c> is missing.
    /// </summary>
    /// <param name="mode">The clock mode under test.</param>
    [TestMethod]
    [DataRow(ClockMode.Fixed)]
    [DataRow(ClockMode.Offset)]
    public void FixedOrOffsetMode_WithoutStartAt_Throws(ClockMode mode)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Create(mode, startAt: null));

        StringAssert.Contains(ex.Message, "Clock:StartAt");
    }

    /// <summary>
    /// Verifies that <see cref="ClockMode.System"/> succeeds when <c>StartAt</c> is null.
    /// </summary>
    [TestMethod]
    public void SystemMode_WithoutStartAt_DoesNotThrow()
    {
        var provider = Create(ClockMode.System, startAt: null);

        Assert.IsNotNull(provider);
    }

    // ---------- time zones ----------

    /// <summary>
    /// Verifies that <c>StartAt</c> is interpreted in the configured time zone when converting to UTC and local time.
    /// </summary>
    [TestMethod]
    public void StartAt_IsInterpretedInTheConfiguredTimeZone()
    {
        var provider = Create(ClockMode.Fixed, StartAt, Tokyo);

        // 07:00 in Tokyo == 22:00 UTC the previous day.
        Assert.AreEqual(StartUtc.AddHours(-9), provider.GetUtcNow());
        Assert.AreEqual(StartAt, provider.GetLocalNow().DateTime);
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.LocalTimeZone"/> matches the configured time zone identifier.
    /// </summary>
    [TestMethod]
    public void LocalTimeZone_UsesConfiguredTimeZoneId()
    {
        var provider = Create(ClockMode.System, timeZoneId: Tokyo);

        Assert.AreEqual(Tokyo, provider.LocalTimeZone.Id);
    }

    /// <summary>
    /// Verifies that empty or whitespace time zone identifiers fall back to the server local time zone.
    /// </summary>
    /// <param name="timeZoneId">The blank time zone identifier to test.</param>
    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void LocalTimeZone_WhenIdIsBlank_FallsBackToServerLocal(string timeZoneId)
    {
        var provider = Create(ClockMode.System, timeZoneId: timeZoneId);

        Assert.AreEqual(TimeZoneInfo.Local.Id, provider.LocalTimeZone.Id);
    }

    /// <summary>
    /// Verifies that a null time zone identifier falls back to the server local time zone.
    /// </summary>
    [TestMethod]
    public void LocalTimeZone_WhenIdIsNull_FallsBackToServerLocal()
    {
        var provider = Create(ClockMode.System, timeZoneId: null);

        Assert.AreEqual(TimeZoneInfo.Local.Id, provider.LocalTimeZone.Id);
    }

    /// <summary>
    /// Verifies that an unknown time zone identifier throws <see cref="TimeZoneNotFoundException"/>.
    /// </summary>
    [TestMethod]
    public void UnknownTimeZoneId_Throws()
    {
        Assert.Throws<TimeZoneNotFoundException>(
            () => Create(ClockMode.System, timeZoneId: "Not/AZone"));
    }

    // ---------- SetNow / SetLocal ----------

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.SetNow"/> updates the current time on a running clock and keeps advancing.
    /// </summary>
    [TestMethod]
    public void SetNow_WhenRunning_ShiftsClockAndKeepsTicking()
    {
        var provider = Create(ClockMode.System);
        var target = new DateTimeOffset(2027, 3, 4, 5, 6, 7, TimeSpan.Zero);

        provider.SetNow(target);

        Assert.AreEqual(target, provider.GetUtcNow());
        Assert.IsFalse(provider.IsFrozen);

        real.Advance(TimeSpan.FromHours(1));

        Assert.AreEqual(target.AddHours(1), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.SetNow"/> updates the time while keeping a frozen clock frozen.
    /// </summary>
    [TestMethod]
    public void SetNow_WhenFrozen_StaysFrozenAtNewValue()
    {
        var provider = Create(ClockMode.Fixed, StartAt);
        var target = new DateTimeOffset(2027, 3, 4, 5, 6, 7, TimeSpan.Zero);

        provider.SetNow(target);
        real.Advance(TimeSpan.FromHours(3));

        Assert.IsTrue(provider.IsFrozen);
        Assert.AreEqual(target, provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.SetNow"/> converts non-UTC offsets to UTC.
    /// </summary>
    [TestMethod]
    public void SetNow_ConvertsNonUtcOffsetsToUtc()
    {
        var provider = Create(ClockMode.Fixed, StartAt);

        provider.SetNow(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.FromHours(2)));

        Assert.AreEqual(new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero), provider.GetUtcNow());
        Assert.AreEqual(TimeSpan.Zero, provider.GetUtcNow().Offset);
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.SetLocal"/> interprets wall-clock input in the configured time zone.
    /// </summary>
    [TestMethod]
    public void SetLocal_InterpretsWallClockInConfiguredTimeZone()
    {
        var provider = Create(ClockMode.Fixed, StartAt, Tokyo);

        provider.SetLocal(new DateTime(2027, 1, 1, 18, 30, 0));

        Assert.AreEqual(new DateTimeOffset(2027, 1, 1, 9, 30, 0, TimeSpan.Zero), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.SetLocal"/> ignores the <see cref="DateTimeKind"/> of the input value.
    /// </summary>
    [TestMethod]
    public void SetLocal_IgnoresDateTimeKindOfInput()
    {
        var provider = Create(ClockMode.Fixed, StartAt, Tokyo);

        provider.SetLocal(DateTime.SpecifyKind(new DateTime(2027, 1, 1, 18, 30, 0), DateTimeKind.Utc));

        Assert.AreEqual(new DateTimeOffset(2027, 1, 1, 9, 30, 0, TimeSpan.Zero), provider.GetUtcNow());
    }

    // ---------- Advance ----------

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Advance"/> shifts the time of a frozen clock while keeping it frozen.
    /// </summary>
    [TestMethod]
    public void Advance_WhenFrozen_MovesFrozenTime()
    {
        var provider = Create(ClockMode.Fixed, StartAt);

        provider.Advance(TimeSpan.FromHours(2));

        Assert.IsTrue(provider.IsFrozen);
        Assert.AreEqual(StartUtc.AddHours(2), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Advance"/> adjusts the offset of a running clock.
    /// </summary>
    [TestMethod]
    public void Advance_WhenRunning_AddsToOffset()
    {
        var provider = Create(ClockMode.Offset, StartAt);

        provider.Advance(TimeSpan.FromDays(1));
        real.Advance(TimeSpan.FromMinutes(10));

        Assert.AreEqual(StartUtc.AddDays(1).AddMinutes(10), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Advance"/> supports negative time deltas.
    /// </summary>
    [TestMethod]
    public void Advance_AcceptsNegativeDelta()
    {
        var provider = Create(ClockMode.Fixed, StartAt);

        provider.Advance(TimeSpan.FromHours(-1));

        Assert.AreEqual(StartUtc.AddHours(-1), provider.GetUtcNow());
    }

    // ---------- Freeze / Resume ----------

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Freeze"/> stops a running clock at its current time.
    /// </summary>
    [TestMethod]
    public void Freeze_StopsARunningClock()
    {
        var provider = Create(ClockMode.Offset, StartAt);

        provider.Freeze();
        real.Advance(TimeSpan.FromHours(1));

        Assert.IsTrue(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that calling <see cref="AppTimeProvider.Freeze"/> on an already frozen clock preserves the frozen timestamp.
    /// </summary>
    [TestMethod]
    public void Freeze_WhenAlreadyFrozen_DoesNotChangeFrozenTime()
    {
        var provider = Create(ClockMode.Fixed, StartAt);
        provider.Advance(TimeSpan.FromHours(4));

        provider.Freeze();

        Assert.AreEqual(StartUtc.AddHours(4), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Resume"/> unfreezes the clock and resumes ticking from the frozen timestamp.
    /// </summary>
    [TestMethod]
    public void Resume_ContinuesTickingFromFrozenValue()
    {
        var provider = Create(ClockMode.Fixed, StartAt);

        real.Advance(TimeSpan.FromHours(10)); // time passes while frozen
        provider.Resume();

        Assert.IsFalse(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());

        real.Advance(TimeSpan.FromMinutes(5));

        Assert.AreEqual(StartUtc.AddMinutes(5), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that calling <see cref="AppTimeProvider.Resume"/> when the clock is not frozen is a no-op.
    /// </summary>
    [TestMethod]
    public void Resume_WhenNotFrozen_IsNoOp()
    {
        var provider = Create(ClockMode.Offset, StartAt);

        provider.Resume();

        Assert.IsFalse(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());
    }

    // ---------- Reset ----------

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Reset"/> restores <see cref="ClockMode.Fixed"/> back to a frozen <see cref="StartAt"/>.
    /// </summary>
    [TestMethod]
    public void Reset_RestoresFixedModeToFrozenStartAt()
    {
        var provider = Create(ClockMode.Fixed, StartAt);
        provider.Advance(TimeSpan.FromDays(3));
        provider.Resume();

        provider.Reset();

        Assert.IsTrue(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Reset"/> restores <see cref="ClockMode.Offset"/> back to ticking from <see cref="StartAt"/>.
    /// </summary>
    [TestMethod]
    public void Reset_RestoresOffsetModeToRunningFromStartAt()
    {
        var provider = Create(ClockMode.Offset, StartAt);
        provider.SetNow(new DateTimeOffset(2040, 1, 1, 0, 0, 0, TimeSpan.Zero));
        provider.Freeze();

        provider.Reset();

        Assert.IsFalse(provider.IsFrozen);
        Assert.AreEqual(StartUtc, provider.GetUtcNow());

        real.Advance(TimeSpan.FromMinutes(1));

        Assert.AreEqual(StartUtc.AddMinutes(1), provider.GetUtcNow());
    }

    /// <summary>
    /// Verifies that <see cref="AppTimeProvider.Reset"/> restores <see cref="ClockMode.System"/> back to current real time.
    /// </summary>
    [TestMethod]
    public void Reset_RestoresSystemModeToRealTime()
    {
        var provider = Create(ClockMode.System);
        provider.SetNow(new DateTimeOffset(2040, 1, 1, 0, 0, 0, TimeSpan.Zero));

        provider.Reset();

        Assert.AreEqual(RealNow, provider.GetUtcNow());
    }
}