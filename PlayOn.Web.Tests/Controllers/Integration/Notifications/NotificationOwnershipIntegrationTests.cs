using Microsoft.EntityFrameworkCore;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Notifications;

[TestClass]
public sealed class NotificationOwnershipIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Read_OwnNotification_MarksItRead()
    {
        var notification = CreateNotification(RegularUserId, "Read this notification");
        await WithDbAsync(async db =>
        {
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient();
        var response = await PostFormWithTokenAsync(
            client,
            "/Notifications",
            $"/Notifications/Read?id={notification.Id}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var isRead = await WithDbAsync(db => db.Notifications
            .Where(item => item.Id == notification.Id)
            .Select(item => item.IsRead)
            .SingleAsync());
        Assert.IsTrue(isRead);
    }

    [TestMethod]
    public async Task Read_OtherUsersNotification_DoesNotChangeIt()
    {
        var notification = CreateNotification(
            AdministratorUserId,
            "Another user's notification");

        await WithDbAsync(async db =>
        {
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient(RegularUserId);
        var response = await PostFormWithTokenAsync(
            client,
            "/Notifications",
            $"/Notifications/Read?id={notification.Id}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");

        var isRead = await WithDbAsync(db => db.Notifications
            .Where(item => item.Id == notification.Id)
            .Select(item => item.IsRead)
            .SingleAsync());
        Assert.IsFalse(isRead);
    }
}
