using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Authorization;

[TestClass]
public sealed class AuthorizationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task NotificationsPage_AnonymousRequest_IsChallenged()
    {
        var response = await AnonymousClient.GetAsync("/Notifications");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task NotificationsApi_AnonymousRequest_IsChallenged()
    {
        var response = await AnonymousClient.GetAsync("/api/notifications");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task AdminDashboard_AnonymousRequest_IsChallenged()
    {
        var response = await AnonymousClient.GetAsync("/Admin/Dashboard");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task AdminDashboard_AuthenticatedNonAdministrator_IsForbidden()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync("/Admin/Dashboard");

        Assert.AreEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [TestMethod]
    public async Task AdminSportsCreate_Administrator_CanAccessForm()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Sports/Create");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "Default minimum players");
    }

    [TestMethod]
    public async Task MatchesCreate_AnonymousRequest_IsChallenged()
    {
        var response = await AnonymousClient.GetAsync("/Matches/Create");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
