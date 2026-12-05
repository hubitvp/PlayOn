using Microsoft.EntityFrameworkCore;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Players;

[TestClass]
public sealed class PlayersIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Details_ExistingPlayer_ReturnsProfile()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Players/Details?id={RegularUserId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Player");
    }

    [TestMethod]
    public async Task Details_UnknownPlayer_RendersNotFoundErrorPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Players/Details?id={Guid.NewGuid()}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }

    [TestMethod]
    public async Task Edit_Get_ReturnsCurrentUsersProfileForm()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync("/Players/Edit");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Display name");
    }

    [TestMethod]
    public async Task Edit_ValidForm_UpdatesCurrentUserInDatabase()
    {
        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Players/Edit",
            "/Players/Edit",
            new Dictionary<string, string>
            {
                ["DisplayName"] = "Updated Player",
                ["City"] = "Veliko Tarnovo"
            });

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var user = await WithDbAsync(db => db.Users.SingleAsync(x => x.Id == RegularUserId));
        Assert.AreEqual("Updated Player", user.DisplayName);
        Assert.AreEqual("Veliko Tarnovo", user.City);
    }

    [TestMethod]
    public async Task Edit_InvalidForm_DoesNotChangeProfile()
    {
        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Players/Edit",
            "/Players/Edit",
            new Dictionary<string, string>
            {
                ["DisplayName"] = " ",
                ["City"] = "Svishtov"
            });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var user = await WithDbAsync(db => db.Users.SingleAsync(x => x.Id == RegularUserId));
        Assert.AreEqual("Player", user.DisplayName);
    }
}
