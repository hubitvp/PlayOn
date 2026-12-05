using PlayOn.Common.Extensions;
using PlayOn.Web.Tests.Helpers;

namespace PlayOn.Services.Tests.Infrastructure;

/// <summary>
/// A frozen clock plus the "local now / today" values the services derive from it.
/// The values are read through the application's own GetLocalDateTime extension, so tests stay correct
/// whatever time-zone conversion that extension applies.
/// </summary>
internal sealed class TestClock
{
    public FixedTimeProvider Provider { get; } = new(
        new DateTimeOffset(2026, 12, 5, 10, 0, 0, TimeSpan.Zero));

    public DateTime Now => Provider.GetLocalDateTime();

    public DateOnly Today => DateOnly.FromDateTime(Now);
}
