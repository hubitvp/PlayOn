using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for NotificationServiceTests.</summary>
[TestClass]
public sealed class NotificationServiceTests : PlayOnServiceTest
{
    private static async Task<(PlayOnDbContext DbContext, INotificationService NotificationService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();

        var notificationService = serviceProvider.GetRequiredService<INotificationService>();
        return (dbContext, notificationService);
    }

    private static async Task<ApplicationUser> AddUserAsync(PlayOnDbContext dbContext, string name)
    {
        var user = TestData.NewUser(name);
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();
        return user;
    }

    private static async Task<Notification> AddNotificationAsync(
        PlayOnDbContext dbContext,
        ApplicationUser owner,
        DateTime? createdOn = null,
        bool isRead = false,
        NotificationType type = NotificationType.MatchConfirmed,
        string? message = null,
        Guid? matchId = null)
    {
        var notification = TestData.NewNotification(owner, createdOn, isRead, type, message, matchId);
        dbContext.Notifications.Add(notification);
        await dbContext.SaveChangesAsync();
        return notification;
    }

    // ---------------- GetSinglePageAsync ----------------

    /// <summary>Verifies GetSinglePageAsync NullPageRequest Throws behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NullPageRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (_, notificationService) = await CreateServicesAsync(scope.ServiceProvider);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => notificationService.GetSinglePageAsync(Guid.NewGuid(), null!));
    }

    /// <summary>Verifies GetSinglePageAsync NoNotifications ReturnsEmptyPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NoNotifications_ReturnsEmptyPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");

        var response = await notificationService.GetSinglePageAsync(user.Id, new PageRequestData());

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        Assert.AreEqual(1, response.ResponseData.PageInfo.TotalPages);
    }

    /// <summary>Verifies GetSinglePageAsync ReturnsOnlyTheNotificationsOfTheUser NewestFirst behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsOnlyTheNotificationsOfTheUser_NewestFirst()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var other = await AddUserAsync(dbContext, "Someone else");
        var oldest = await AddNotificationAsync(dbContext, user, TestData.Now.AddDays(-3));
        var newest = await AddNotificationAsync(dbContext, user, TestData.Now.AddHours(-1));
        var middle = await AddNotificationAsync(dbContext, user, TestData.Now.AddDays(-1));
        await AddNotificationAsync(dbContext, other, TestData.Now);

        var response = await notificationService.GetSinglePageAsync(user.Id, new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { newest.Id, middle.Id, oldest.Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalItemsCount);
    }

    /// <summary>Verifies GetSinglePageAsync MapsTheNotification behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheNotification()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var organiser = await AddUserAsync(dbContext, "Organiser");
        var sport = TestData.NewSport("Tennis");
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(TestData.Today.AddDays(5));
        var match = TestData.NewMatch(organiser, sport, court, venue);
        dbContext.Matches.Add(match);
        await dbContext.SaveChangesAsync();
        var notification = await AddNotificationAsync(
            dbContext, user, TestData.Now.AddHours(-2), isRead: true,
            NotificationType.Promoted, "You are in!", match.Id);

        var response = await notificationService.GetSinglePageAsync(user.Id, new PageRequestData());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(notification.Id, item.Id);
        Assert.AreEqual(NotificationType.Promoted, item.Type);
        Assert.AreEqual("You are in!", item.Message);
        Assert.AreEqual(match.Id, item.MatchId);
        Assert.IsTrue(item.IsRead);
        Assert.AreEqual(notification.CreatedOn, item.CreatedOn);
    }

    /// <summary>Verifies GetSinglePageAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var notifications = new List<Notification>();
        for (var i = 1; i <= 5; i++)
        {
            notifications.Add(await AddNotificationAsync(dbContext, user, TestData.Now.AddHours(-i)));
        }

        var response = await notificationService.GetSinglePageAsync(
            user.Id, new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { notifications[2].Id, notifications[3].Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
    }

    /// <summary>Verifies GetSinglePageAsync PageBeyondTheEnd ReturnsTheLastPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_PageBeyondTheEnd_ReturnsTheLastPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        for (var i = 1; i <= 3; i++)
        {
            await AddNotificationAsync(dbContext, user, TestData.Now.AddHours(-i));
        }

        var response = await notificationService.GetSinglePageAsync(
            user.Id, new PageRequestData { PageNumber = 50, PageSize = 2 });

        Assert.AreEqual(2, response.ResponseData.PageInfo.PageNumber);
        Assert.AreEqual(1, response.ResponseData.PageItems.Count);
    }

    // ---------------- GetUnreadCountAsync ----------------

    /// <summary>Verifies GetUnreadCountAsync CountsOnlyUnreadNotificationsOfTheUser behavior.</summary>
    [TestMethod]
    public async Task GetUnreadCountAsync_CountsOnlyUnreadNotificationsOfTheUser()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var other = await AddUserAsync(dbContext, "Someone else");
        await AddNotificationAsync(dbContext, user);
        await AddNotificationAsync(dbContext, user);
        await AddNotificationAsync(dbContext, user, isRead: true);
        await AddNotificationAsync(dbContext, other);

        var response = await notificationService.GetUnreadCountAsync(user.Id);

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(2, response.ResponseData);
    }

    /// <summary>Verifies GetUnreadCountAsync NoNotifications ReturnsZero behavior.</summary>
    [TestMethod]
    public async Task GetUnreadCountAsync_NoNotifications_ReturnsZero()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");

        var response = await notificationService.GetUnreadCountAsync(user.Id);

        Assert.AreEqual(0, response.ResponseData);
    }

    // ---------------- GetMainResponseModelAsync ----------------

    /// <summary>Verifies GetMainResponseModelAsync ReturnsThePageAndTheUnreadCount behavior.</summary>
    [TestMethod]
    public async Task GetMainResponseModelAsync_ReturnsThePageAndTheUnreadCount()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var other = await AddUserAsync(dbContext, "Someone else");
        await AddNotificationAsync(dbContext, user, TestData.Now.AddHours(-3));
        await AddNotificationAsync(dbContext, user, TestData.Now.AddHours(-2), isRead: true);
        await AddNotificationAsync(dbContext, user, TestData.Now.AddHours(-1));
        await AddNotificationAsync(dbContext, other);

        var response = await notificationService.GetMainResponseModelAsync(user.Id, new PageRequestData());

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(3, response.ResponseData.Page.PageItems.Count);
        Assert.AreEqual(2, response.ResponseData.UnreadCount);
    }

    /// <summary>Verifies GetMainResponseModelAsync NullPageRequest Throws behavior.</summary>
    [TestMethod]
    public async Task GetMainResponseModelAsync_NullPageRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (_, notificationService) = await CreateServicesAsync(scope.ServiceProvider);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => notificationService.GetMainResponseModelAsync(Guid.NewGuid(), null!));
    }

    // ---------------- MarkAsReadAsync ----------------

    /// <summary>Verifies MarkAsReadAsync UnknownNotification ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task MarkAsReadAsync_UnknownNotification_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (_, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var userId = Guid.NewGuid();

        var response = await notificationService.MarkAsReadAsync(userId, Guid.NewGuid());

        Assert.IsFalse(response.IsSuccess);
        Assert.AreEqual(ServiceStatus.NotFound, response.Status);
    }

    /// <summary>Verifies MarkAsReadAsync NotificationOfAnotherUser ReturnsForbiddenAndKeepsItUnread behavior.</summary>
    [TestMethod]
    public async Task MarkAsReadAsync_NotificationOfAnotherUser_ReturnsForbiddenAndKeepsItUnread()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var other = await AddUserAsync(dbContext, "Someone else");
        var notification = await AddNotificationAsync(dbContext, other);

        var response = await notificationService.MarkAsReadAsync(user.Id, notification.Id);
        var persistedReadState = await dbContext.Notifications.AsNoTracking()
            .Where(x => x.Id == notification.Id)
            .Select(x => x.IsRead)
            .SingleAsync();

        Assert.AreEqual(ServiceStatus.Forbidden, response.Status);
        Assert.IsFalse(persistedReadState);
    }

    /// <summary>Verifies MarkAsReadAsync UnreadNotification MarksItReadAndSaves behavior.</summary>
    [TestMethod]
    public async Task MarkAsReadAsync_UnreadNotification_MarksItReadAndSaves()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var notification = await AddNotificationAsync(dbContext, user, message: "Hello");

        var response = await notificationService.MarkAsReadAsync(user.Id, notification.Id);
        var persistedReadState = await dbContext.Notifications.AsNoTracking()
            .Where(x => x.Id == notification.Id)
            .Select(x => x.IsRead)
            .SingleAsync();

        Assert.IsTrue(response.IsSuccess);
        Assert.IsTrue(persistedReadState);
        Assert.IsTrue(response.ResponseData.IsRead);
        Assert.AreEqual(notification.Id, response.ResponseData.Id);
        Assert.AreEqual("Hello", response.ResponseData.Message);
    }

    /// <summary>Verifies MarkAsReadAsync AlreadyReadNotification SucceedsWithoutSaving behavior.</summary>
    [TestMethod]
    public async Task MarkAsReadAsync_AlreadyReadNotification_SucceedsWithoutSaving()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var notification = await AddNotificationAsync(dbContext, user, isRead: true);

        var response = await notificationService.MarkAsReadAsync(user.Id, notification.Id);
        var persistedReadState = await dbContext.Notifications.AsNoTracking()
            .Where(x => x.Id == notification.Id)
            .Select(x => x.IsRead)
            .SingleAsync();

        Assert.IsTrue(response.IsSuccess);
        Assert.IsTrue(response.ResponseData.IsRead);
        Assert.IsTrue(persistedReadState);
    }

    // ---------------- MarkAllAsReadAsync ----------------

    /// <summary>Verifies MarkAllAsReadAsync NothingUnread ReturnsZeroWithoutSaving behavior.</summary>
    [TestMethod]
    public async Task MarkAllAsReadAsync_NothingUnread_ReturnsZeroWithoutSaving()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var notification = await AddNotificationAsync(dbContext, user, isRead: true);

        var response = await notificationService.MarkAllAsReadAsync(user.Id);
        var persistedReadState = await dbContext.Notifications.AsNoTracking()
            .Where(x => x.Id == notification.Id)
            .Select(x => x.IsRead)
            .SingleAsync();

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(0, response.ResponseData);
        Assert.IsTrue(persistedReadState);
    }

    /// <summary>Verifies MarkAllAsReadAsync MarksOnlyTheUnreadNotificationsOfTheUser behavior.</summary>
    [TestMethod]
    public async Task MarkAllAsReadAsync_MarksOnlyTheUnreadNotificationsOfTheUser()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, notificationService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = await AddUserAsync(dbContext, "Me");
        var other = await AddUserAsync(dbContext, "Someone else");
        var first = await AddNotificationAsync(dbContext, user);
        var second = await AddNotificationAsync(dbContext, user);
        var alreadyRead = await AddNotificationAsync(dbContext, user, isRead: true);
        var foreign = await AddNotificationAsync(dbContext, other);

        var response = await notificationService.MarkAllAsReadAsync(user.Id);
        var persistedStates = await dbContext.Notifications.AsNoTracking()
            .Where(x => new[] { first.Id, second.Id, alreadyRead.Id, foreign.Id }.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.IsRead);

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(2, response.ResponseData);
        Assert.IsTrue(persistedStates[first.Id]);
        Assert.IsTrue(persistedStates[second.Id]);
        Assert.IsTrue(persistedStates[alreadyRead.Id]);
        Assert.IsFalse(persistedStates[foreign.Id]);
    }
}
