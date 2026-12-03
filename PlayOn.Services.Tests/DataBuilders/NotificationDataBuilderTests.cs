using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Notifications.ResponseModels;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for NotificationDataBuilderTests.</summary>
[TestClass]
public class NotificationDataBuilderTests
{
    private static Notification CreateNotification(Guid? matchId)
    {
        return new Notification
        {
            Id = ModelFactory.Id(31),
            UserId = ModelFactory.Id(1),
            Type = NotificationType.MatchConfirmed,
            Message = "Padel After Work has enough players and will go ahead.",
            MatchId = matchId,
            IsRead = true,
            CreatedOn = new DateTime(2026, 10, 30, 10, 0, 0)
        };
    }

    /// <summary>Verifies Notification Projection Maps Every Field.</summary>
    [TestMethod]
    public void NotificationProjection_MapsEveryField()
    {
        var notification = CreateNotification(ModelFactory.Id(5));

        var result = NotificationDataBuilder.NotificationProjection().Compile()(notification);

        Assert.AreEqual(notification.Id, result.Id);
        Assert.AreEqual(NotificationType.MatchConfirmed, result.Type);
        Assert.AreEqual(notification.Message, result.Message);
        Assert.AreEqual(ModelFactory.Id(5), result.MatchId);
        Assert.IsTrue(result.IsRead);
        Assert.AreEqual(new DateTime(2026, 10, 30, 10, 0, 0), result.CreatedOn);
    }

    /// <summary>Verifies Notification Projection Notification Without Match Has Null Match Id.</summary>
    [TestMethod]
    public void NotificationProjection_NotificationWithoutMatch_HasNullMatchId()
    {
        var notification = CreateNotification(null);

        var result = NotificationDataBuilder.NotificationProjection().Compile()(notification);

        Assert.IsNull(result.MatchId);
    }

    /// <summary>Verifies Notification To Response Model Gives The Same Result As The Projection.</summary>
    [TestMethod]
    public void NotificationToResponseModel_GivesTheSameResultAsTheProjection()
    {
        var notification = CreateNotification(ModelFactory.Id(5));

        var projected = NotificationDataBuilder.NotificationProjection().Compile()(notification);
        var mapped = NotificationDataBuilder.NotificationToResponseModel(notification);

        Assert.AreEqual(projected.Id, mapped.Id);
        Assert.AreEqual(projected.Type, mapped.Type);
        Assert.AreEqual(projected.Message, mapped.Message);
        Assert.AreEqual(projected.MatchId, mapped.MatchId);
        Assert.AreEqual(projected.IsRead, mapped.IsRead);
        Assert.AreEqual(projected.CreatedOn, mapped.CreatedOn);
    }

    /// <summary>Verifies To Notification Response Model Keeps Page And Unread Count.</summary>
    [TestMethod]
    public void ToNotificationResponseModel_KeepsPageAndUnreadCount()
    {
        var page = new PageResult<NotificationResponseModelData>(
            Array.Empty<NotificationResponseModelData>(),
            new PageInfo(1, 10, 0));

        var result = NotificationDataBuilder.ToNotificationResponseModel(page, 7);

        Assert.AreSame(page, result.Page);
        Assert.AreEqual(7, result.UnreadCount);
    }

    /// <summary>Verifies Notification To Entity Creates An Unread Notification With The Given Values.</summary>
    [TestMethod]
    public void NotificationToEntity_CreatesAnUnreadNotificationWithTheGivenValues()
    {
        var userId = ModelFactory.Id(2);
        var matchId = ModelFactory.Id(6);
        var now = new DateTime(2026, 11, 2, 8, 15, 0);

        var result = NotificationDataBuilder.NotificationToEntity(
            userId,
            NotificationType.StrikeAdded,
            "You received a strike.",
            matchId,
            now);

        Assert.AreEqual(userId, result.UserId);
        Assert.AreEqual(NotificationType.StrikeAdded, result.Type);
        Assert.AreEqual("You received a strike.", result.Message);
        Assert.AreEqual(matchId, result.MatchId);
        Assert.IsFalse(result.IsRead);
        Assert.AreEqual(now, result.CreatedOn);
        Assert.AreNotEqual(Guid.Empty, result.Id);
    }

    /// <summary>Verifies Notification To Entity Without Match Leaves Match Id Null.</summary>
    [TestMethod]
    public void NotificationToEntity_WithoutMatch_LeavesMatchIdNull()
    {
        var result = NotificationDataBuilder.NotificationToEntity(
            ModelFactory.Id(2),
            NotificationType.RatingReceived,
            "You were rated.",
            null,
            ModelFactory.SampleNow);

        Assert.IsNull(result.MatchId);
    }
}
