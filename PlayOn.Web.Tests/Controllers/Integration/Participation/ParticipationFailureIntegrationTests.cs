using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Participation;

[TestClass]
public sealed class ParticipationFailureIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Leave_OrganiserCannotLeaveOwnMatch()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Leave?id={matchId}",
            new Dictionary<string, string>());

        // Conflict is displayed as a message on the match details page.
        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var organiserParticipation = await WithDbAsync(db => db.MatchParticipants
            .SingleAsync(item => item.MatchId == matchId && item.UserId == AdministratorUserId));
        Assert.AreEqual(ParticipantStatus.Joined, organiserParticipation.Status);
    }

    [TestMethod]
    public async Task Join_CancelledMatch_RedirectsWithoutCreatingParticipation()
    {
        var matchId = await SeedMatchAsync(
            AdministratorUserId,
            status: MatchStatus.Cancelled,
            addOrganiserAsParticipant: false);

        using var client = CreateAuthenticatedClient(RegularUserId);
        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Join?id={matchId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var participationExists = await WithDbAsync(db => db.MatchParticipants.AnyAsync(item =>
            item.MatchId == matchId && item.UserId == RegularUserId));
        Assert.IsFalse(participationExists);
    }

    [TestMethod]
    public async Task Leave_NonParticipant_RedirectsWithoutChangingMatch()
    {
        var matchId = await SeedMatchAsync(
            AdministratorUserId,
            status: MatchStatus.Open,
            addRegularParticipant: false);

        using var client = CreateAuthenticatedClient(RegularUserId);
        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Leave?id={matchId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var matchStatus = await WithDbAsync(db => db.Matches
            .Where(item => item.Id == matchId)
            .Select(item => item.Status)
            .SingleAsync());
        Assert.AreEqual(MatchStatus.Open, matchStatus);
    }
}
