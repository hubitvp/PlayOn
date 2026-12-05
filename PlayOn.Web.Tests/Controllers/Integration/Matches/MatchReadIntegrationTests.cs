using PlayOn.Common.Helpers;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Matches;

[TestClass]
public sealed class MatchReadIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Details_ExistingMatchWithCanonicalSlug_ReturnsDetailsPage()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync(
            $"/Matches/Details?id={matchId}&slug={Slug.Create("Integration test football match")}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "Integration test football match");
    }

    [TestMethod]
    public async Task Details_MissingSlug_RedirectsToCanonicalUrl()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync($"/Matches/Details?id={matchId}");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        StringAssert.Contains(
            response.Headers.Location?.ToString() ?? string.Empty,
            "integration-test-football-match");
    }

    [TestMethod]
    public async Task Roster_ExistingMatch_ReturnsHtmlFragment()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync($"/Matches/Roster?id={matchId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "Administrator");
    }

    [TestMethod]
    public async Task Edit_NonOrganiserNonAdmin_ShowsForbiddenErrorPage()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(RegularUserId);

        var response = await client.GetAsync($"/Matches/Edit?id={matchId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "GAME OVER");
    }

    [TestMethod]
    public async Task Create_AuthenticatedUser_ReturnsFormWithOptions()
    {
        // The seeded match helper creates the related sport, court, venue and court-sport link.
        await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync("/Matches/Create");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        StringAssert.Contains(html, "Sport");
        StringAssert.Contains(html, "Court");
    }

    [TestMethod]
    public async Task Cancel_Organiser_ReturnsConfirmationPage()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await client.GetAsync($"/Matches/Cancel?id={matchId}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "Integration test football match");
    }
}
