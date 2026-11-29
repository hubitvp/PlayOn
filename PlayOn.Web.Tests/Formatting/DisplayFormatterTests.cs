using System.Globalization;
using PlayOn.Web.DataBuilders.Formatting;

namespace PlayOn.Web.Tests.Formatting;

/// <summary>
/// Unit tests for <see cref="DisplayFormatter"/> verifying date, time, price, and culture-invariant formatting behavior.
/// </summary>
[TestClass]
public class DisplayFormatterTests
{
    /// <summary>
    /// Reference sample timestamp (Wednesday, 11 November 2026, 18:30) used across formatting tests.
    /// </summary>
    // Wednesday, 11 November 2026, 18:30
    private static readonly DateTime Sample = new(2026, 11, 11, 18, 30, 0);

    /// <summary>
    /// Formatter instance under test.
    /// </summary>
    private readonly DisplayFormatter formatter = new();

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.DateTime(DateTime)"/> formats values using the long date pattern with the year and time.
    /// </summary>
    [TestMethod]
    public void DateTime_UsesLongFormatWithYear()
    {
        Assert.AreEqual("Wednesday, 11 November 2026, 18:30", formatter.DateTime(Sample));
    }

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.ShortDateTime(DateTime)"/> omits the year from the formatted output.
    /// </summary>
    [TestMethod]
    public void ShortDateTime_OmitsYear()
    {
        Assert.AreEqual("Wednesday, 11 November  18:30", formatter.ShortDateTime(Sample));
    }

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.Date(DateOnly)"/> formats dates using the long date format.
    /// </summary>
    [TestMethod]
    public void Date_UsesLongDateFormat()
    {
        Assert.AreEqual("Wednesday, 11 November 2026", formatter.Date(new DateOnly(2026, 11, 11)));
    }

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.ShortDate(DateOnly)"/> formats dates using abbreviated day and month names.
    /// </summary>
    [TestMethod]
    public void ShortDate_UsesAbbreviatedNames()
    {
        Assert.AreEqual("Wed 11 Nov 2026", formatter.ShortDate(new DateOnly(2026, 11, 11)));
    }

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.Time(TimeOnly)"/> formats <see cref="TimeOnly"/> values using a 24-hour clock.
    /// </summary>
    [TestMethod]
    public void Time_TimeOnly_Uses24HourClock()
    {
        Assert.AreEqual("18:30", formatter.Time(new TimeOnly(18, 30)));
    }

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.Time(DateTime)"/> extracts and formats the time portion using a 24-hour clock.
    /// </summary>
    [TestMethod]
    public void Time_DateTime_Uses24HourClock()
    {
        Assert.AreEqual("18:30", formatter.Time(Sample));
    }

    /// <summary>
    /// Verifies that single-digit hours and minutes are zero-padded when formatting time.
    /// </summary>
    [TestMethod]
    public void Time_PadsSingleDigitHours()
    {
        Assert.AreEqual("07:05", formatter.Time(new TimeOnly(7, 5)));
    }

    /// <summary>
    /// Verifies that <see cref="TimeOnly.MinValue"/> formats as <c>00:00</c>.
    /// </summary>
    [TestMethod]
    public void Time_Midnight_IsZeroZero()
    {
        Assert.AreEqual("00:00", formatter.Time(TimeOnly.MinValue));
    }

    /// <summary>
    /// Verifies that single-digit day numbers are zero-padded in <see cref="DisplayFormatter.Date(DateOnly)"/>.
    /// </summary>
    [TestMethod]
    public void Date_PadsSingleDigitDay()
    {
        Assert.AreEqual("Sunday, 01 November 2026", formatter.Date(new DateOnly(2026, 11, 1)));
    }

    /// <summary>
    /// Verifies that <see cref="DisplayFormatter.Price(decimal)"/> always renders two decimal places without thousands separators.
    /// </summary>
    /// <param name="input">Invariant decimal string parsed as the input price.</param>
    /// <param name="expected">Expected formatted price string.</param>
    [TestMethod]
    [DataRow("7.5", "7.50")]
    [DataRow("7", "7.00")]
    [DataRow("0", "0.00")]
    [DataRow("1234.567", "1234.57")]
    [DataRow("12.3", "12.30")]
    public void Price_AlwaysHasTwoDecimals_AndNoThousandsSeparator(string input, string expected)
    {
        Assert.AreEqual(expected, formatter.Price(decimal.Parse(input, CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Verifies that formatting methods remain unaffected when <see cref="CultureInfo.CurrentCulture"/> changes to another culture.
    /// </summary>
    [TestMethod]
    public void AllFormatters_IgnoreCurrentCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("bg-BG");

            Assert.AreEqual("Wednesday, 11 November 2026, 18:30", formatter.DateTime(Sample));
            Assert.AreEqual("Wed 11 Nov 2026", formatter.ShortDate(new DateOnly(2026, 11, 11)));
            Assert.AreEqual("7.50", formatter.Price(7.5m));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}