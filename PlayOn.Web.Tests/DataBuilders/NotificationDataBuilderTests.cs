using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Services.Data.Notifications.ResponseModels;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class NotificationDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private NotificationDataBuilder CreateBuilder() => new(formatter.Object);

    [TestMethod]
    public void NotificationToViewModel_MapsThePlainFields()
    {
        var matchId = Samples.Id(8);

        var result = CreateBuilder().NotificationToViewModel(Samples.Notification(matchId: matchId));

        Assert.AreEqual(Samples.Id(31), result.Id);
        Assert.AreEqual("Padel After Work has enough players.", result.Message);
        Assert.AreEqual(matchId, result.MatchId);
        Assert.IsTrue(result.IsRead);
    }

    [TestMethod]
    public void NotificationToViewModel_NoMatch_LeavesMatchIdNull()
    {
        var result = CreateBuilder().NotificationToViewModel(Samples.Notification());

        Assert.IsNull(result.MatchId);
    }

    [TestMethod]
    public void NotificationToViewModel_CreatedOnIsFormattedByTheFormatter()
    {
        var result = CreateBuilder().NotificationToViewModel(Samples.Notification());

        Assert.AreEqual("DT[2026-10-30 10:00]", result.CreatedOn);
        formatter.Verify(f => f.DateTime(new DateTime(2026, 10, 30, 10, 0, 0)), Times.Once);
    }

    [TestMethod]
    [DataRow(NotificationType.Promoted, "bi bi-arrow-up-circle text-success")]
    [DataRow(NotificationType.MatchConfirmed, "bi bi-check-circle text-primary")]
    [DataRow(NotificationType.MatchCancelled, "bi bi-x-circle text-danger")]
    [DataRow(NotificationType.RatingReceived, "bi bi-star text-warning")]
    [DataRow(NotificationType.StrikeAdded, "bi bi-exclamation-triangle text-danger")]
    public void NotificationToViewModel_IconDependsOnTheNotificationType(NotificationType type, string expected)
    {
        var result = CreateBuilder().NotificationToViewModel(Samples.Notification(type));

        Assert.AreEqual(expected, result.IconCss);
    }

    [TestMethod]
    public void NotificationToViewModel_EveryKnownTypeHasADedicatedIcon()
    {
        var builder = CreateBuilder();

        var icons = Enum.GetValues<NotificationType>()
            .Select(t => builder.NotificationToViewModel(Samples.Notification(t)).IconCss)
            .ToList();

        Assert.IsFalse(
            icons.Contains("bi bi-bell"),
            "A NotificationType value falls through to the default bell icon.");
    }

    [TestMethod]
    public void NotificationToViewModel_UnknownType_FallsBackToTheBellIcon()
    {
        var result = CreateBuilder().NotificationToViewModel(Samples.Notification((NotificationType)999));

        Assert.AreEqual("bi bi-bell", result.IconCss);
    }

    [TestMethod]
    public void NotificationListToViewModel_CopiesTheUnreadCountAndMapsThePage()
    {
        var response = new NotificationResponseModel
        {
            Page = Samples.PageOf(Samples.Notification(), Samples.Notification(NotificationType.Promoted)),
            UnreadCount = 7
        };

        var result = CreateBuilder().NotificationListToViewModel(response);

        Assert.AreEqual(7, result.UnreadCount);
        Assert.AreEqual(2, result.Page.PageItems.Count);
        Assert.AreEqual("bi bi-arrow-up-circle text-success", result.Page.PageItems[1].IconCss);
        Assert.AreEqual(2, result.Page.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public void NotificationListToViewModel_EmptyPage_GivesNoItems()
    {
        var response = new NotificationResponseModel { Page = Samples.PageOf<NotificationResponseModelData>(), UnreadCount = 0 };

        var result = CreateBuilder().NotificationListToViewModel(response);

        Assert.AreEqual(0, result.Page.PageItems.Count);
        Assert.AreEqual(0, result.UnreadCount);
    }
}
