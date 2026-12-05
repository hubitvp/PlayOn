using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Participation;

[TestClass]
public sealed class ParticipationIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Mine_AuthenticatedUser_ReturnsUpcomingMatchesPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync("/Participation/Mine");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task Join_OpenMatch_AddsParticipantAndConfirmsMatchAtMinimum()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId, minPlayers: 2, maxPlayers: 4);
        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Join?id={matchId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);

        var state = await WithDbAsync(async db => new
        {
            Participant = await db.MatchParticipants.SingleAsync(x =>
                x.MatchId == matchId && x.UserId == RegularUserId),
            Match = await db.Matches.SingleAsync(x => x.Id == matchId)
        });

        Assert.AreEqual(ParticipantStatus.Joined, state.Participant.Status);
        Assert.AreEqual(MatchStatus.Confirmed, state.Match.Status);
    }

    [TestMethod]
    public async Task Join_SameUserTwice_DoesNotCreateDuplicateParticipation()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId, minPlayers: 2, maxPlayers: 4);
        using var client = CreateAuthenticatedClient();

        var first = await PostFormWithTokenAsync(
            client, "/Matches/Create", $"/Participation/Join?id={matchId}", new Dictionary<string, string>());
        var second = await PostFormWithTokenAsync(
            client, "/Matches/Create", $"/Participation/Join?id={matchId}", new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, first.StatusCode);
        Assert.AreEqual(HttpStatusCode.Redirect, second.StatusCode);

        var count = await WithDbAsync(db => db.MatchParticipants.CountAsync(x =>
            x.MatchId == matchId && x.UserId == RegularUserId));
        Assert.AreEqual(1, count);
    }

    [TestMethod]
    public async Task Leave_JoinedMatch_CancelsParticipationAndReopensMatch()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId, minPlayers: 2, maxPlayers: 4);
        using var client = CreateAuthenticatedClient();

        await PostFormWithTokenAsync(
            client, "/Matches/Create", $"/Participation/Join?id={matchId}", new Dictionary<string, string>());

        var leave = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Leave?id={matchId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, leave.StatusCode);

        var state = await WithDbAsync(async db => new
        {
            Participant = await db.MatchParticipants.SingleAsync(x =>
                x.MatchId == matchId && x.UserId == RegularUserId),
            Match = await db.Matches.SingleAsync(x => x.Id == matchId)
        });

        Assert.AreEqual(ParticipantStatus.Cancelled, state.Participant.Status);
        Assert.AreEqual(MatchStatus.Open, state.Match.Status);
    }


    [TestMethod]
    public async Task Join_FullMatch_AddsUserToWaitlist()
    {
        var matchId = await SeedMatchAsync(
            AdministratorUserId,
            minPlayers: 2,
            maxPlayers: 2,
            status: MatchStatus.Confirmed,
            addRegularParticipant: true);
        using var client = CreateAuthenticatedClient(ThirdUserId);

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Join?id={matchId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var status = await WithDbAsync(db => db.MatchParticipants
            .Where(x => x.MatchId == matchId && x.UserId == ThirdUserId)
            .Select(x => x.Status)
            .SingleAsync());
        Assert.AreEqual(ParticipantStatus.Waitlisted, status);
    }

    [TestMethod]
    public async Task Join_AfterLeaving_ReactivatesExistingParticipation()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId, minPlayers: 2, maxPlayers: 4);
        using var client = CreateAuthenticatedClient();

        await PostFormWithTokenAsync(
            client, "/Matches/Create", $"/Participation/Join?id={matchId}", new Dictionary<string, string>());
        await PostFormWithTokenAsync(
            client, "/Matches/Create", $"/Participation/Leave?id={matchId}", new Dictionary<string, string>());
        var rejoin = await PostFormWithTokenAsync(
            client, "/Matches/Create", $"/Participation/Join?id={matchId}", new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.Redirect, rejoin.StatusCode);
        var participantRows = await WithDbAsync(db => db.MatchParticipants
            .Where(x => x.MatchId == matchId && x.UserId == RegularUserId)
            .ToListAsync());
        Assert.AreEqual(1, participantRows.Count);
        Assert.AreEqual(ParticipantStatus.Joined, participantRows[0].Status);
    }

    [TestMethod]
    public async Task Join_MissingMatch_RendersApplicationErrorPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Participation/Join?id={Guid.NewGuid()}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }
}
