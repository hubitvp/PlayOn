using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Admin;

[TestClass]
public sealed class AdminReadIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Dashboard_Administrator_ReturnsDashboard()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Dashboard/Index");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task UsersIndex_Administrator_ReturnsUserList()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Users/Index");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "player@example.test");
    }

    [TestMethod]
    public async Task VenuesIndex_Administrator_ReturnsVenueList()
    {
        using var client = CreateAuthenticatedClient(
            AdministratorUserId,
            RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Venues/Index");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
