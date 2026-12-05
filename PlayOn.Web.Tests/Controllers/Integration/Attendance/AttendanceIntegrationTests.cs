using Microsoft.EntityFrameworkCore;
using PlayOn.Web.Tests.Substitutes;
using System.Net;
namespace PlayOn.Web.Tests.Controllers.Integration.Attendance;

[TestClass]
public sealed class AttendanceIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Attendance_GetForMissingMatch_RendersErrorPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Matches/Attendance?id={Guid.NewGuid()}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }


    [TestMethod]
    public async Task Attendance_CompletedMatch_RecordsAttendanceAndUpdatesPlayerStatistics()
    {
        var matchId = await SeedMatchAsync(
            AdministratorUserId,
            status: PlayOn.Common.Enums.MatchStatus.Confirmed,
            daysFromToday: -1);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await PostFormWithTokenAsync(
            client,
            $"/Matches/Attendance?id={matchId}",
            $"/Matches/Attendance?id={matchId}",
            new Dictionary<string, string>
            {
                ["MatchId"] = matchId.ToString(),
                ["Players[0].UserId"] = AdministratorUserId.ToString(),
                ["Players[0].Attended"] = "true"
            });

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var state = await WithDbAsync(async db => new
        {
            Match = await db.Matches.SingleAsync(x => x.Id == matchId),
            Participant = await db.MatchParticipants.SingleAsync(x =>
                x.MatchId == matchId && x.UserId == AdministratorUserId),
            User = await db.Users.SingleAsync(x => x.Id == AdministratorUserId)
        });
        Assert.AreEqual(PlayOn.Common.Enums.MatchStatus.Completed, state.Match.Status);
        Assert.AreEqual(PlayOn.Common.Enums.ParticipantStatus.Attended, state.Participant.Status);
        Assert.AreEqual(1, state.User.MatchesPlayed);
    }

    [TestMethod]
    public async Task Attendance_PostWithoutPlayers_DoesNotChangeMatchStatistics()
    {
        var matchId = await SeedMatchAsync(AdministratorUserId);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            $"/Matches/Attendance?id={matchId}",
            new Dictionary<string, string>());

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var matchesPlayed = await WithDbAsync(db => db.Users
            .Where(x => x.Id == AdministratorUserId)
            .Select(x => x.MatchesPlayed)
            .SingleAsync());
        Assert.AreEqual(0, matchesPlayed);
    }
}
