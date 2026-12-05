using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class AdminDashboardDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private AdminDashboardDataBuilder CreateBuilder() => new(formatter.Object);

    [TestMethod]
    public void DashboardToViewModel_MapsEveryCounter()
    {
        var result = CreateBuilder().DashboardToViewModel(Samples.AdminDashboard());

        Assert.AreEqual(1, result.UsersCount);
        Assert.AreEqual(2, result.ActiveUsersCount);
        Assert.AreEqual(3, result.MatchesCount);
        Assert.AreEqual(4, result.UpcomingMatchesCount);
        Assert.AreEqual(5, result.CancelledMatchesCount);
        Assert.AreEqual(6, result.SportsCount);
        Assert.AreEqual(7, result.VenuesCount);
        Assert.AreEqual(8, result.FreeVenuesCount);
        Assert.AreEqual(9, result.RatingsCount);
    }

    [TestMethod]
    public void DashboardToViewModel_NoUpcomingMatches_GivesAnEmptyList()
    {
        var result = CreateBuilder().DashboardToViewModel(Samples.AdminDashboard());

        Assert.AreEqual(0, result.UpcomingMatches.Count);
        formatter.VerifyNoOtherCalls();
    }

    [TestMethod]
    public void DashboardToViewModel_MapsEveryUpcomingMatchInOrder()
    {
        var source = Samples.AdminDashboard(
            Samples.AdminUpcomingMatch(1),
            Samples.AdminUpcomingMatch(2),
            Samples.AdminUpcomingMatch(3));

        var result = CreateBuilder().DashboardToViewModel(source);

        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2), Samples.Id(3) },
            result.UpcomingMatches.Select(x => x.Id).ToArray());
    }

    [TestMethod]
    public void UpcomingMatchToViewModel_MapsTextAndCountFields()
    {
        var source = Samples.AdminUpcomingMatch(5);

        var result = CreateBuilder().UpcomingMatchToViewModel(source);

        Assert.AreEqual(Samples.Id(5), result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(14, result.Joined);
        Assert.AreEqual(22, result.MaxPlayers);
    }

    [TestMethod]
    public void UpcomingMatchToViewModel_StartsAtIsTheShortDateAndTheTimeJoinedByACommaAndSpace()
    {
        var result = CreateBuilder().UpcomingMatchToViewModel(Samples.AdminUpcomingMatch());

        Assert.AreEqual("SD[2026-11-07], T[10:00]", result.StartsAt);
        formatter.Verify(f => f.ShortDate(Samples.Date), Times.Once);
        formatter.Verify(f => f.Time(Samples.Start), Times.Once);
    }

    [TestMethod]
    [DataRow(MatchStatus.Open, "Open")]
    [DataRow(MatchStatus.Confirmed, "Confirmed")]
    [DataRow(MatchStatus.Cancelled, "Cancelled")]
    [DataRow(MatchStatus.Completed, "Completed")]
    public void UpcomingMatchToViewModel_StatusIsTheEnumName(MatchStatus status, string expected)
    {
        var result = CreateBuilder().UpcomingMatchToViewModel(Samples.AdminUpcomingMatch(1, status));

        Assert.AreEqual(expected, result.Status);
    }
}
