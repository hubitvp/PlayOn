using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Matches;

[TestClass]
public sealed class MatchWorkflowIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Create_Get_ReturnsFormWithOptions()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync("/Matches/Create");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Organise a match");
    }

    [TestMethod]
    public async Task Create_InvalidForm_RedisplaysFormWithoutCreatingMatch()
    {
        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            "/Matches/Create",
            new Dictionary<string, string>
            {
                ["Title"] = "",
                ["DurationMinutes"] = "60",
                ["MinPlayers"] = "2",
                ["MaxPlayers"] = "4",
                ["MinSkill"] = "0",
                ["MaxSkill"] = "2",
                ["PricePerPlayer"] = "5"
            });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var count = await WithDbAsync(db => db.Matches.CountAsync());
        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public async Task Details_ExistingMatchWithoutSlug_RedirectsToCanonicalUrl()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync($"/Matches/Details/{matchId}");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.IsNotNull(response.Headers.Location);
        StringAssert.Contains(response.Headers.Location.ToString(), matchId.ToString());
        StringAssert.Contains(response.Headers.Location.ToString(), "integration-test-football-match");
    }

    [TestMethod]
    public async Task Roster_ExistingMatch_ReturnsPlayersPartial()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync($"/Matches/Roster?id={matchId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Administrator");
    }

    [TestMethod]
    public async Task Roster_MissingMatch_ReturnsNotFound()
    {
        var response = await AnonymousClient.GetAsync($"/Matches/Roster?id={Guid.NewGuid()}");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task Edit_OrganiserCanOpenEditForm()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await client.GetAsync($"/Matches/Edit?id={matchId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task Edit_NonOrganiserCannotEditMatch()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(RegularUserId);

        var response = await client.GetAsync($"/Matches/Edit?id={matchId}");

        // The application deliberately renders service errors with an HTTP 200 page.
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }


    [TestMethod]
    public async Task Edit_ValidForm_UpdatesMatch()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await PostFormWithTokenAsync(
            client,
            $"/Matches/Edit?id={matchId}",
            $"/Matches/Edit?id={matchId}",
            new Dictionary<string, string>
            {
                ["RowVersion"] = Convert.ToBase64String(new byte[] { 1 }),
                ["Title"] = "Updated integration match",
                ["Description"] = "Updated by an integration test",
                ["DurationMinutes"] = "60",
                ["MinPlayers"] = "2",
                ["MaxPlayers"] = "4",
                ["MinSkill"] = "0",
                ["MaxSkill"] = "2",
                ["PricePerPlayer"] = "5"
            });

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var title = await WithDbAsync(db => db.Matches
            .Where(x => x.Id == matchId)
            .Select(x => x.Title)
            .SingleAsync());
        Assert.AreEqual("Updated integration match", title);
    }

    [TestMethod]
    public async Task Cancel_ValidReason_CancelsMatchAndNotifiesParticipants()
    {
        var matchId = await SeedMatchAsync(
            AdministratorUserId,
            minPlayers: 2,
            maxPlayers: 4,
            status: MatchStatus.Confirmed,
            addRegularParticipant: true);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await PostFormWithTokenAsync(
            client,
            $"/Matches/Cancel?id={matchId}",
            $"/Matches/Cancel?id={matchId}",
            new Dictionary<string, string>
            {
                ["Reason"] = "Unsafe weather conditions"
            });

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var state = await WithDbAsync(async db => new
        {
            Match = await db.Matches.SingleAsync(x => x.Id == matchId),
            Notification = await db.Notifications.SingleAsync(x =>
                x.MatchId == matchId && x.UserId == RegularUserId)
        });
        Assert.AreEqual(MatchStatus.Cancelled, state.Match.Status);
        StringAssert.Contains(state.Match.CancelReason!, "Unsafe weather");
        Assert.AreEqual(RegularUserId, state.Notification.UserId);
    }

    [TestMethod]
    public async Task Cancel_OrganiserCanOpenConfirmationPage()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await client.GetAsync($"/Matches/Cancel?id={matchId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task Attendance_MissingMatch_RendersErrorPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Matches/Attendance?id={Guid.NewGuid()}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }


    [TestMethod]
    public async Task Details_ExistingMatchWithCanonicalSlug_ReturnsDetailsPage()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync(
            $"/Matches/Details/{matchId}/integration-test-football-match");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Integration test football match");
    }

    [TestMethod]
    public async Task Index_SeededUpcomingMatch_ReturnsItInSearchResults()
    {
        await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync("/Matches?term=Integration%20test%20football%20match");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Integration test football match");
    }

    [TestMethod]
    public async Task MatchSearch_InvalidSkillValue_RedisplaysSearchPage()
    {
        var response = await AnonymousClient.GetAsync("/Matches?skill=not-a-skill");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "Matches");
    }
}
