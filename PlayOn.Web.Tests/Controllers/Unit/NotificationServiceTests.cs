using PlayOn.Data.Models;
using PlayOn.Services.Data;

namespace PlayOn.Services.Tests;

[TestClass]
public class NotificationServiceTests
{
    private sealed class Fixture
    {
        public Fixture(params Notification[] notifications)
        {
            Notifications = new RepositoryMock<Notification>(notifications);
            Sut = new NotificationService(Notifications.Object);
        }

        public RepositoryMock<Notification> Notifications { get; }

        public NotificationService Sut { get; }
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    // ---------- GetUnreadCountAsync ----------

    [TestMethod]
    public async Task GetUnreadCountAsync_CountsOnlyTheUsersUnreadNotifications()
    {
        var userId = Guid.NewGuid();
        var f = new Fixture(
            TestData.NewNotification(userId, isRead: false),
            TestData.NewNotification(userId, isRead: false),
            TestData.NewNotification(userId, isRead: true),
            TestData.NewNotification(Guid.NewGuid(), isRead: false));

        var response = await f.Sut.GetUnreadCountAsync(userId);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(2, response.ResponseData);
    }

    [TestMethod]
    public async Task GetUnreadCountAsync_WithNoNotifications_ReturnsZero()
    {
        var f = new Fixture();

        var response = await f.Sut.GetUnreadCountAsync(Guid.NewGuid());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData);
    }

    // ---------- GetSinglePageAsync ----------

    [TestMethod]
    public async Task GetSinglePageAsync_NullPageRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => f.Sut.GetSinglePageAsync(Guid.NewGuid(), null!));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsOnlyTheUsersNotificationsNewestFirst()
    {
        var userId = Guid.NewGuid();
        var oldest = TestData.NewNotification(userId, createdOn: new DateTime(2026, 11, 1), message: "oldest");
        var newest = TestData.NewNotification(userId, createdOn: new DateTime(2026, 12, 3), message: "newest");
        var middle = TestData.NewNotification(userId, createdOn: new DateTime(2026, 11, 20), message: "middle");
        var someoneElses = TestData.NewNotification(Guid.NewGuid(), createdOn: new DateTime(2026, 12, 4), message: "other");
        var f = new Fixture(oldest, newest, middle, someoneElses);

        var response = await f.Sut.GetSinglePageAsync(userId, Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(
            new[] { "newest", "middle", "oldest" },
            response.ResponseData.PageItems.Select(x => x.Message).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_MapsAllFields()
    {
        var userId = Guid.NewGuid();
        var matchId = Guid.NewGuid();
        var notification = TestData.NewNotification(userId, isRead: true, createdOn: new DateTime(2026, 12, 2, 8, 30, 0), message: "Hi");
        notification.MatchId = matchId;
        var f = new Fixture(notification);

        var response = await f.Sut.GetSinglePageAsync(userId, Page());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(notification.Id, item.Id);
        Assert.AreEqual(notification.Type, item.Type);
        Assert.AreEqual("Hi", item.Message);
        Assert.AreEqual(matchId, item.MatchId);
        Assert.IsTrue(item.IsRead);
        Assert.AreEqual(new DateTime(2026, 12, 2, 8, 30, 0), item.CreatedOn);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SecondPage_SkipsTheFirstPage()
    {
        var userId = Guid.NewGuid();
        var notifications = Enumerable.Range(1, 5)
            .Select(i => TestData.NewNotification(userId, createdOn: new DateTime(2026, 12, i), message: $"n{i}"))
            .ToArray();
        var f = new Fixture(notifications);

        var response = await f.Sut.GetSinglePageAsync(userId, Page(number: 2, size: 2));

        CollectionAssert.AreEqual(
            new[] { "n3", "n2" },
            response.ResponseData.PageItems.Select(x => x.Message).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_UserWithoutNotifications_ReturnsEmptyPage()
    {
        var f = new Fixture(TestData.NewNotification(Guid.NewGuid()));

        var response = await f.Sut.GetSinglePageAsync(Guid.NewGuid(), Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
    }

    // ---------- GetMainResponseModelAsync ----------

    [TestMethod]
    public async Task GetMainResponseModelAsync_CombinesThePageWithTheUnreadCount()
    {
        var userId = Guid.NewGuid();
        var f = new Fixture(
            TestData.NewNotification(userId, isRead: false, createdOn: new DateTime(2026, 12, 2)),
            TestData.NewNotification(userId, isRead: true, createdOn: new DateTime(2026, 12, 1)),
            TestData.NewNotification(userId, isRead: false, createdOn: new DateTime(2026, 11, 30)));

        var response = await f.Sut.GetMainResponseModelAsync(userId, Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(3, response.ResponseData.Page.PageItems.Count);
        Assert.AreEqual(2, response.ResponseData.UnreadCount);
    }

    // ---------- MarkAsReadAsync ----------

    [TestMethod]
    public async Task MarkAsReadAsync_UnknownNotification_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewNotification(Guid.NewGuid()));

        var response = await f.Sut.MarkAsReadAsync(Guid.NewGuid(), Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
        Assert.AreEqual(0, f.Notifications.SaveCount);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_NotificationOfAnotherUser_ReturnsForbiddenAndDoesNotChangeIt()
    {
        var owner = Guid.NewGuid();
        var notification = TestData.NewNotification(owner, isRead: false);
        var f = new Fixture(notification);

        var response = await f.Sut.MarkAsReadAsync(Guid.NewGuid(), notification.Id);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
        Assert.IsFalse(notification.IsRead);
        Assert.AreEqual(0, f.Notifications.SaveCount);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_UnreadNotification_MarksItReadAndSaves()
    {
        var userId = Guid.NewGuid();
        var notification = TestData.NewNotification(userId, isRead: false, message: "Welcome");
        var f = new Fixture(notification);

        var response = await f.Sut.MarkAsReadAsync(userId, notification.Id);

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(notification.IsRead);
        Assert.IsTrue(response.ResponseData.IsRead);
        Assert.AreEqual(notification.Id, response.ResponseData.Id);
        Assert.AreEqual("Welcome", response.ResponseData.Message);
        Assert.AreEqual(1, f.Notifications.SaveCount);
    }

    [TestMethod]
    public async Task MarkAsReadAsync_AlreadyReadNotification_SucceedsWithoutSaving()
    {
        var userId = Guid.NewGuid();
        var notification = TestData.NewNotification(userId, isRead: true);
        var f = new Fixture(notification);

        var response = await f.Sut.MarkAsReadAsync(userId, notification.Id);

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(response.ResponseData.IsRead);
        Assert.AreEqual(0, f.Notifications.SaveCount);
    }

    // ---------- MarkAllAsReadAsync ----------

    [TestMethod]
    public async Task MarkAllAsReadAsync_WithNothingUnread_ReturnsZeroWithoutSaving()
    {
        var userId = Guid.NewGuid();
        var f = new Fixture(TestData.NewNotification(userId, isRead: true));

        var response = await f.Sut.MarkAllAsReadAsync(userId);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData);
        Assert.AreEqual(0, f.Notifications.SaveCount);
    }

    [TestMethod]
    public async Task MarkAllAsReadAsync_MarksOnlyTheUsersUnreadNotificationsAndSavesOnce()
    {
        var userId = Guid.NewGuid();
        var mine1 = TestData.NewNotification(userId, isRead: false);
        var mine2 = TestData.NewNotification(userId, isRead: false);
        var mineRead = TestData.NewNotification(userId, isRead: true);
        var theirs = TestData.NewNotification(Guid.NewGuid(), isRead: false);
        var f = new Fixture(mine1, mine2, mineRead, theirs);

        var response = await f.Sut.MarkAllAsReadAsync(userId);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(2, response.ResponseData);
        Assert.IsTrue(mine1.IsRead);
        Assert.IsTrue(mine2.IsRead);
        Assert.IsFalse(theirs.IsRead, "Another user's notification must not be touched.");
        Assert.AreEqual(1, f.Notifications.SaveCount);
    }
}
