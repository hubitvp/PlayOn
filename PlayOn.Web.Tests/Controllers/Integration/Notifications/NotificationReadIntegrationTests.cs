using Microsoft.EntityFrameworkCore;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Notifications;

[TestClass]
public sealed class NotificationReadIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Read_OwnNotification_MarksItAsRead()
    {
        var notificationId = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            var notification = CreateNotification(RegularUserId, "Read this notification");
            notification.Id = notificationId;
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient();
        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Notifications/Read?id={notificationId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var isRead = await WithDbAsync(db => db.Notifications
            .Where(x => x.Id == notificationId)
            .Select(x => x.IsRead)
            .SingleAsync());
        Assert.IsTrue(isRead);
    }

    [TestMethod]
    public async Task Read_AnotherUsersNotification_DoesNotChangeIt()
    {
        var notificationId = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            var notification = CreateNotification(AdministratorUserId, "Not your notification");
            notification.Id = notificationId;
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient();
        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Notifications/Read?id={notificationId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var isRead = await WithDbAsync(db => db.Notifications
            .Where(x => x.Id == notificationId)
            .Select(x => x.IsRead)
            .SingleAsync());
        Assert.IsFalse(isRead);
    }
}
