using Moq;
using PlayOn.Web.DataBuilders.Formatting;
using System.Globalization;

namespace PlayOn.Web.Tests.Helpers;

/// <summary>
/// Creates a Moq mock of <see cref="IDisplayFormatter"/> that returns short, predictable
/// tags instead of real formatted text. The builders are then tested for what they
/// pass to the formatter and where they place the result, not for the formatting itself.
/// <para>
/// Tags: <c>DT[2026-11-07 10:00]</c>, <c>SDT[...]</c>, <c>D[2026-11-07]</c>, <c>SD[...]</c>,
/// <c>T[10:00]</c> (time only), <c>TD[2026-11-07 10:00]</c> (time from a date and time),
/// <c>P[7.5]</c> (price).
/// </para>
/// </summary>
internal static class FormatterMock
{
    private const string DateTimePattern = "yyyy-MM-dd HH:mm";

    private const string DatePattern = "yyyy-MM-dd";

    private const string TimePattern = "HH:mm";

    internal static Mock<IDisplayFormatter> Create()
    {
        var mock = new Mock<IDisplayFormatter>();
        var culture = CultureInfo.InvariantCulture;

        mock.Setup(f => f.DateTime(It.IsAny<DateTime>()))
            .Returns((DateTime v) => $"DT[{v.ToString(DateTimePattern, culture)}]");
        mock.Setup(f => f.ShortDateTime(It.IsAny<DateTime>()))
            .Returns((DateTime v) => $"SDT[{v.ToString(DateTimePattern, culture)}]");
        mock.Setup(f => f.Date(It.IsAny<DateOnly>()))
            .Returns((DateOnly v) => $"D[{v.ToString(DatePattern, culture)}]");
        mock.Setup(f => f.ShortDate(It.IsAny<DateOnly>()))
            .Returns((DateOnly v) => $"SD[{v.ToString(DatePattern, culture)}]");
        mock.Setup(f => f.Time(It.IsAny<TimeOnly>()))
            .Returns((TimeOnly v) => $"T[{v.ToString(TimePattern, culture)}]");
        mock.Setup(f => f.Time(It.IsAny<DateTime>()))
            .Returns((DateTime v) => $"TD[{v.ToString(DateTimePattern, culture)}]");
        mock.Setup(f => f.Price(It.IsAny<decimal>()))
            .Returns((decimal v) => $"P[{v.ToString(culture)}]");

        return mock;
    }
}
