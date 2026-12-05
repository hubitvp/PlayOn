using Microsoft.EntityFrameworkCore;
using PlayOn.Web.Tests.Substitutes;
using System.Net;
using System.Text.Json;

namespace PlayOn.Web.Tests.Controllers.Integration.Notifications;

[TestClass]
public sealed class NotificationsIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task GetLatest_ReturnsUnreadCountForCurrentUserOnly()
    {
        await WithDbAsync(async db =>
        {
            db.Notifications.AddRange(
                CreateNotification(RegularUserId, "First unread"),
                CreateNotification(RegularUserId, "Second unread"),
                CreateNotification(RegularUserId, "Already read", isRead: true),
                CreateNotification(AdministratorUserId, "Other user's unread"));
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient();
        var response = await client.GetAsync("/api/notifications");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.AreEqual(2, json.RootElement.GetProperty("unread").GetInt32());
    }

    [TestMethod]
    public async Task Index_ReturnsOnlyCurrentUsersNotifications()
    {
        await WithDbAsync(async db =>
        {
            db.Notifications.AddRange(
                CreateNotification(RegularUserId, "My notification"),
                CreateNotification(AdministratorUserId, "Private administrator notification"));
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient();
        var response = await client.GetAsync("/Notifications");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "My notification");
        Assert.IsFalse(html.Contains(
            "Private administrator notification",
            StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ReadAll_PostMarksOnlyCurrentUsersNotificationsAsRead()
    {
        await WithDbAsync(async db =>
        {
            db.Notifications.AddRange(
                CreateNotification(RegularUserId, "First"),
                CreateNotification(RegularUserId, "Second"),
                CreateNotification(AdministratorUserId, "Keep unread"));
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Notifications",
            "/Notifications/ReadAll",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var states = await WithDbAsync(db =>
            db.Notifications
                .OrderBy(notification => notification.Message)
                .Select(notification => new
                {
                    notification.UserId,
                    notification.IsRead
                })
                .ToListAsync());

        Assert.AreEqual(2, states.Count(item =>
            item.UserId == RegularUserId && item.IsRead));

        Assert.IsTrue(states.Any(item =>
            item.UserId == AdministratorUserId && !item.IsRead));
    }
}
