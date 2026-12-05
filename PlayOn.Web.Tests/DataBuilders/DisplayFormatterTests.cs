using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class DisplayFormatterTests
{
    private readonly DisplayFormatter formatter = new();

    private static readonly DateTime Moment = new(2026, 11, 7, 9, 5, 0);

    [TestMethod]
    public void DateTime_UsesTheLongDateWithYearAndTime()
    {
        Assert.AreEqual("Saturday, 07 November 2026, 09:05", formatter.DateTime(Moment));
    }

    [TestMethod]
    public void ShortDateTime_UsesTheLongDateWithoutYear()
    {
        // The format string contains two spaces before the time ("dd MMMM  HH:mm").
        Assert.AreEqual("Saturday, 07 November  09:05", formatter.ShortDateTime(Moment));
    }

    [TestMethod]
    public void Date_UsesTheLongDateWithYear()
    {
        Assert.AreEqual("Saturday, 07 November 2026", formatter.Date(new DateOnly(2026, 11, 7)));
    }

    [TestMethod]
    public void ShortDate_UsesAbbreviatedDayAndMonth()
    {
        Assert.AreEqual("Sat 07 Nov 2026", formatter.ShortDate(new DateOnly(2026, 11, 7)));
    }

    [TestMethod]
    [DataRow(0, 0, "00:00")]
    [DataRow(9, 5, "09:05")]
    [DataRow(18, 30, "18:30")]
    [DataRow(23, 59, "23:59")]
    public void Time_FromTimeOnly_UsesTwentyFourHourClock(int hour, int minute, string expected)
    {
        Assert.AreEqual(expected, formatter.Time(new TimeOnly(hour, minute)));
    }

    [TestMethod]
    public void Time_FromDateTime_UsesTwentyFourHourClockAndIgnoresTheDate()
    {
        Assert.AreEqual("09:05", formatter.Time(Moment));
        Assert.AreEqual("23:45", formatter.Time(new DateTime(2030, 1, 1, 23, 45, 59)));
    }

    [TestMethod]
    [DataRow("0", "0.00")]
    [DataRow("7.5", "7.50")]
    [DataRow("7", "7.00")]
    [DataRow("1234.567", "1234.57")]
    [DataRow("500", "500.00")]
    public void Price_AlwaysHasTwoDecimalDigitsWithoutThousandsSeparator(string value, string expected)
    {
        var amount = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

        Assert.AreEqual(expected, formatter.Price(amount));
    }

    [TestMethod]
    [DataRow("de-DE")]
    [DataRow("bg-BG")]
    [DataRow("fr-FR")]
    public void Output_DoesNotDependOnTheCurrentCulture(string cultureName)
    {
        AssertEx.WithCulture(cultureName, () =>
        {
            Assert.AreEqual("Saturday, 07 November 2026, 09:05", formatter.DateTime(Moment));
            Assert.AreEqual("Sat 07 Nov 2026", formatter.ShortDate(new DateOnly(2026, 11, 7)));
            Assert.AreEqual("09:05", formatter.Time(Moment));
            Assert.AreEqual("7.50", formatter.Price(7.5m));
        });
    }


}
