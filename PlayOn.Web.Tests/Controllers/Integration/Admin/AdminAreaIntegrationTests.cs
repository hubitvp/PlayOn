using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Admin;

[TestClass]
public sealed class AdminAreaIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Dashboard_Administrator_ReturnsDashboard()
    {
        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Dashboard");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task UsersIndex_Administrator_ReturnsUserList()
    {
        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Users");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Player");
    }

    [TestMethod]
    public async Task VenuesIndex_Administrator_ReturnsVenueList()
    {
        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Venues");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task VenuesCreate_Administrator_ReturnsForm()
    {
        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Venues/Create");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task UsersSetActive_DeactivatesTargetUser()
    {
        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);

        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Users",
            $"/Admin/Users/SetActive?id={RegularUserId}&isActive=false",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var isActive = await WithDbAsync(db => db.Users
            .Where(x => x.Id == RegularUserId)
            .Select(x => x.IsActive)
            .SingleAsync());
        Assert.IsFalse(isActive);
    }

    [TestMethod]
    public async Task SportsEdit_ExistingSport_ReturnsEditForm()
    {
        var sportId = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            var sport = CreateSport("Test Sport");
            sport.Id = sportId;
            db.Sports.Add(sport);
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await client.GetAsync($"/Admin/Sports/Edit?id={sportId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Test Sport");
    }

    [TestMethod]
    public async Task SportsDelete_ExistingUnusedSport_RemovesSport()
    {
        var sportId = Guid.NewGuid();
        await WithDbAsync(async db =>
        {
            var sport = CreateSport("Delete Me");
            sport.Id = sportId;
            db.Sports.Add(sport);
            await db.SaveChangesAsync();
        });

        using var client = CreateAuthenticatedClient(AdministratorUserId, RoleNames.Administrator);
        var response = await PostFormWithTokenAsync(
            client,
            "/Admin/Sports/Create",
            $"/Admin/Sports/Delete?id={sportId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var exists = await WithDbAsync(db => db.Sports.AnyAsync(x => x.Id == sportId));
        Assert.IsFalse(exists);
    }
}
