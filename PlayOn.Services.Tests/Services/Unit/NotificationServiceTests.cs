using Moq;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Notifications.ResponseModels;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class NotificationServiceTests
{
    [TestMethod]
    public async Task GetUnreadCountAsync_WhenRepositoryHasNoNotifications_ReturnsZero()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.GetUnreadCountAsync(Guid.NewGuid());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryIsEmpty_ReturnsEmptyPage()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.GetSinglePageAsync(Guid.NewGuid(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRepositoryIsEmpty_ReturnsSuccessfulResponse()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.GetMainResponseModelAsync(Guid.NewGuid(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.UnreadCount);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenPageRequestFails_ReturnsPageFailure()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new Mock<NotificationService>(repository.Mock.Object)
        {
            CallBase = true
        };
        var failure = ServiceResponse<PageResult<NotificationResponseModelData>>.Failure("Notifications unavailable.");
        service.Setup(x => x.GetSinglePageAsync(It.IsAny<Guid>(), It.IsAny<PageRequestData>()))
            .ReturnsAsync(failure);

        var result = await service.Object.GetMainResponseModelAsync(Guid.NewGuid(), new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Notifications unavailable.", result.Errors.Single().ErrorMessage);
        service.Verify(x => x.GetSinglePageAsync(It.IsAny<Guid>(), It.IsAny<PageRequestData>()), Times.Once);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenUnreadCountFails_ReturnsUnreadCountFailure()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new Mock<NotificationService>(repository.Mock.Object)
        {
            CallBase = true
        };
        var page = ServiceResponse<PageResult<NotificationResponseModelData>>
            .Success(PageResult<NotificationResponseModelData>.EmptyPage());
        var failure = ServiceResponse<int>.Failure("Unread count unavailable.");
        service.Setup(x => x.GetSinglePageAsync(It.IsAny<Guid>(), It.IsAny<PageRequestData>()))
            .ReturnsAsync(page);
        service.Setup(x => x.GetUnreadCountAsync(It.IsAny<Guid>()))
            .ReturnsAsync(failure);

        var result = await service.Object.GetMainResponseModelAsync(Guid.NewGuid(), new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Unread count unavailable.", result.Errors.Single().ErrorMessage);
        service.Verify(x => x.GetSinglePageAsync(It.IsAny<Guid>(), It.IsAny<PageRequestData>()), Times.Once);
        service.Verify(x => x.GetUnreadCountAsync(It.IsAny<Guid>()), Times.Once);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_WhenNotificationDoesNotExist_ReturnsNotFound()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.MarkAsReadAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task MarkAllAsReadAsync_WhenThereAreNoUnreadNotifications_ReturnsZeroWithoutSaving()
    {
        var repository = new RepositoryMock<Notification>();
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.MarkAllAsReadAsync(Guid.NewGuid());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRepositoryReturnsNotifications_ReturnsPageAndUnreadCount()
    {
        var userId = ModelFactory.Id(71);
        var unread = new Notification
        {
            Id = ModelFactory.Id(72),
            UserId = userId,
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Match confirmed",
            IsRead = false,
            CreatedOn = ModelFactory.SampleNow
        };
        var read = new Notification
        {
            Id = ModelFactory.Id(73),
            UserId = userId,
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Earlier notification",
            IsRead = true,
            CreatedOn = ModelFactory.SampleNow.AddDays(-1)
        };
        var otherUsersNotification = new Notification
        {
            Id = ModelFactory.Id(74),
            UserId = ModelFactory.Id(75),
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Another user's notification",
            IsRead = false,
            CreatedOn = ModelFactory.SampleNow
        };
        var repository = new RepositoryMock<Notification>();
        repository.Returns(unread, read, otherUsersNotification);
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.GetMainResponseModelAsync(userId, new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(2, result.ResponseData.Page.PageInfo.TotalItemsCount);
        Assert.AreEqual(1, result.ResponseData.UnreadCount);
        Assert.AreEqual(unread.Id, result.ResponseData.Page.PageItems[0].Id);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_WhenOwnedNotificationIsUnread_MarksAndSavesIt()
    {
        var userId = ModelFactory.Id(76);
        var notification = new Notification
        {
            Id = ModelFactory.Id(77),
            UserId = userId,
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Match confirmed",
            IsRead = false,
            CreatedOn = ModelFactory.SampleNow
        };
        var repository = new RepositoryMock<Notification>();
        repository.Returns(notification);
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.MarkAsReadAsync(userId, notification.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.IsTrue(notification.IsRead);
        Assert.AreEqual(notification.Id, result.ResponseData.Id);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task MarkAllAsReadAsync_WhenRepositoryReturnsUnreadRows_UpdatesOnlyTheUsersNotifications()
    {
        var userId = ModelFactory.Id(78);
        var ownUnread = new Notification
        {
            UserId = userId,
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Own unread",
            IsRead = false,
            CreatedOn = ModelFactory.SampleNow
        };
        var ownRead = new Notification
        {
            UserId = userId,
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Own read",
            IsRead = true,
            CreatedOn = ModelFactory.SampleNow.AddDays(-1)
        };
        var otherUnread = new Notification
        {
            UserId = ModelFactory.Id(79),
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Other unread",
            IsRead = false,
            CreatedOn = ModelFactory.SampleNow
        };
        var repository = new RepositoryMock<Notification>();
        repository.Returns(ownUnread, ownRead, otherUnread);
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.MarkAllAsReadAsync(userId);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.ResponseData);
        Assert.IsTrue(ownUnread.IsRead);
        Assert.IsTrue(ownRead.IsRead);
        Assert.IsFalse(otherUnread.IsRead);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_WhenNotificationBelongsToAnotherUser_ReturnsForbidden()
    {
        var notification = new Notification
        {
            Id = ModelFactory.Id(80),
            UserId = ModelFactory.Id(81),
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Match confirmed",
            IsRead = false,
            CreatedOn = ModelFactory.SampleNow
        };
        var repository = new RepositoryMock<Notification>();
        repository.Returns(notification);
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.MarkAsReadAsync(ModelFactory.Id(82), notification.Id);

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
        Assert.IsFalse(notification.IsRead);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_WhenNotificationIsAlreadyRead_ReturnsItWithoutSaving()
    {
        var notification = new Notification
        {
            Id = ModelFactory.Id(83),
            UserId = ModelFactory.Id(84),
            Type = PlayOn.Common.Enums.NotificationType.MatchConfirmed,
            Message = "Match confirmed",
            IsRead = true,
            CreatedOn = ModelFactory.SampleNow
        };
        var repository = new RepositoryMock<Notification>();
        repository.Returns(notification);
        var service = new NotificationService(repository.Mock.Object);

        var result = await service.MarkAsReadAsync(notification.UserId, notification.Id);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(notification.Id, result.ResponseData.Id);
        repository.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
