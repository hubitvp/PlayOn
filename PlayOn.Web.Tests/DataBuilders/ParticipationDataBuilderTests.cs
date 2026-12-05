using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Common.Helpers;
using PlayOn.Services.Data.Participation.ResponseModels;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class ParticipationDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private ParticipationDataBuilder CreateBuilder() => new(formatter.Object);

    [TestMethod]
    public void ParticipationToRequestData_MapsMatchAndUser()
    {
        var result = CreateBuilder().ParticipationToRequestData(Samples.Id(1), Samples.Id(2));

        Assert.AreEqual(Samples.Id(1), result.MatchId);
        Assert.AreEqual(Samples.Id(2), result.UserId);
    }

    [TestMethod]
    [DataRow(MyMatchesTab.Upcoming)]
    [DataRow(MyMatchesTab.Waitlist)]
    [DataRow(MyMatchesTab.Past)]
    [DataRow(MyMatchesTab.Cancelled)]
    public void MyMatchesToRequestData_MapsUserAndTab(MyMatchesTab tab)
    {
        var result = CreateBuilder().MyMatchesToRequestData(Samples.Id(3), tab);

        Assert.AreEqual(Samples.Id(3), result.UserId);
        Assert.AreEqual(tab, result.Tab);
    }

    [TestMethod]
    public void MyMatchesToViewModel_KeepsTheTabAndMapsThePage()
    {
        var page = Samples.PageOf(Samples.MyMatch(), Samples.MyMatch(true));

        var result = CreateBuilder().MyMatchesToViewModel(MyMatchesTab.Past, page);

        Assert.AreEqual(MyMatchesTab.Past, result.Tab);
        Assert.AreEqual(2, result.Page.PageItems.Count);
        Assert.AreEqual(2, result.Page.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public void MyMatchesToViewModel_TheTabDecidesTheLeaveFlagOfEveryItem()
    {
        var page = Samples.PageOf(Samples.MyMatch(), Samples.MyMatch());

        var upcoming = CreateBuilder().MyMatchesToViewModel(MyMatchesTab.Upcoming, page);
        var past = CreateBuilder().MyMatchesToViewModel(MyMatchesTab.Past, page);

        Assert.IsTrue(upcoming.Page.PageItems.All(x => x.CanLeave));
        Assert.IsFalse(past.Page.PageItems.Any(x => x.CanLeave));
    }

    [TestMethod]
    public void MyMatchToViewModel_MapsTheDisplayFields()
    {
        var result = CreateBuilder().MyMatchToViewModel(MyMatchesTab.Upcoming, Samples.MyMatch(canRate: true, waitlistPosition: 4));

        Assert.AreEqual(Samples.Id(1), result.Id);
        Assert.AreEqual(Slug.Create("Saturday Morning Football"), result.Slug);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football.ToCssClass(), result.SportIcon);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual("SDT[2026-11-07 10:00]", result.StartsAt);
        Assert.AreEqual(ParticipantStatus.Joined, result.Status);
        Assert.AreEqual(MatchStatus.Confirmed, result.MatchStatus);
        Assert.AreEqual(4, result.WaitlistPosition);
        Assert.IsTrue(result.CanRate);
    }

    [TestMethod]
    [DataRow(MyMatchesTab.Upcoming, false, true)]
    [DataRow(MyMatchesTab.Waitlist, false, true)]
    [DataRow(MyMatchesTab.Past, false, false)]
    [DataRow(MyMatchesTab.Cancelled, false, false)]
    [DataRow(MyMatchesTab.Upcoming, true, false)]
    [DataRow(MyMatchesTab.Waitlist, true, false)]
    [DataRow(MyMatchesTab.Past, true, false)]
    [DataRow(MyMatchesTab.Cancelled, true, false)]
    public void MyMatchToViewModel_CanLeave_OnlyForUpcomingOrWaitlistMatchesTheUserDoesNotOrganise(
        MyMatchesTab tab,
        bool isOrganiser,
        bool expected)
    {
        var result = CreateBuilder().MyMatchToViewModel(tab, Samples.MyMatch(isOrganiser));

        Assert.AreEqual(expected, result.CanLeave);
    }

    // ---- Messages

    [TestMethod]
    public void JoinToMessage_Waitlisted_ShowsThePositionOnTheWaitingList()
    {
        var source = new JoinMatchResponseModel { Status = ParticipantStatus.Waitlisted, WaitlistPosition = 3, MatchConfirmed = false };

        var result = CreateBuilder().JoinToMessage(source);

        Assert.AreEqual("The match is full. You are number 3 on the waiting list.", result);
    }

    [TestMethod]
    public void JoinToMessage_WaitlistedWinsOverMatchConfirmed()
    {
        var source = new JoinMatchResponseModel { Status = ParticipantStatus.Waitlisted, WaitlistPosition = 1, MatchConfirmed = true };

        var result = CreateBuilder().JoinToMessage(source);

        StringAssert.Contains(result, "waiting list");
    }

    [TestMethod]
    public void JoinToMessage_JoinedAndMatchConfirmed_SaysTheMatchIsConfirmed()
    {
        var source = new JoinMatchResponseModel { Status = ParticipantStatus.Joined, WaitlistPosition = 0, MatchConfirmed = true };

        var result = CreateBuilder().JoinToMessage(source);

        Assert.AreEqual("You joined the match. It now has enough players and is confirmed.", result);
    }

    [TestMethod]
    public void JoinToMessage_JoinedAndMatchNotYetConfirmed_SaysOnlyThatTheUserJoined()
    {
        var source = new JoinMatchResponseModel { Status = ParticipantStatus.Joined, WaitlistPosition = 0, MatchConfirmed = false };

        var result = CreateBuilder().JoinToMessage(source);

        Assert.AreEqual("You joined the match.", result);
    }

    [TestMethod]
    public void LeaveToMessage_LateCancel_WarnsAboutTheStrike()
    {
        var result = CreateBuilder().LeaveToMessage(new LeaveMatchResponseModel { IsLateCancel = true, PromotedAnotherPlayer = false });

        Assert.AreEqual("You left the match. Leaving this late counts as a strike.", result);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LeaveToMessage_NotLate_IsAPlainConfirmation(bool promoted)
    {
        var result = CreateBuilder().LeaveToMessage(new LeaveMatchResponseModel { IsLateCancel = false, PromotedAnotherPlayer = promoted });

        Assert.AreEqual("You left the match.", result);
    }
}
