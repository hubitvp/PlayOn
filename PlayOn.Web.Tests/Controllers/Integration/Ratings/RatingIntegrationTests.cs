using Microsoft.EntityFrameworkCore;
using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Ratings;

[TestClass]
public sealed class RatingIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Create_UnknownMatch_RendersApplicationErrorPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Ratings/Create?matchId={Guid.NewGuid()}");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }

    [TestMethod]
    public async Task Create_EmptyMatchId_RendersNotFoundErrorPage()
    {
        using var client = CreateAuthenticatedClient();

        var response = await client.GetAsync("/Ratings/Create");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(await response.Content.ReadAsStringAsync(), "GAME OVER");
    }


    [TestMethod]
    public async Task Submit_CompletedMatch_SavesRatingAndNotifiesRatedPlayer()
    {
        var matchId = await SeedMatchAsync(
            AdministratorUserId,
            status: PlayOn.Common.Enums.MatchStatus.Completed,
            daysFromToday: -1,
            addRegularParticipant: true,
            organiserParticipantStatus: PlayOn.Common.Enums.ParticipantStatus.Attended,
            regularParticipantStatus: PlayOn.Common.Enums.ParticipantStatus.Attended);
        using var client = CreateAuthenticatedClient(AdministratorUserId);

        var response = await PostFormWithTokenAsync(
            client,
            $"/Ratings/Create?matchId={matchId}",
            "/Ratings/Create",
            new Dictionary<string, string>
            {
                ["MatchId"] = matchId.ToString(),
                ["Players[0].UserId"] = RegularUserId.ToString(),
                ["Players[0].Score"] = "5",
                ["Players[0].Comment"] = "Great teammate"
            });

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        var state = await WithDbAsync(async db => new
        {
            Rating = await db.PlayerRatings.SingleAsync(x =>
                x.MatchId == matchId && x.RaterId == AdministratorUserId && x.RatedUserId == RegularUserId),
            Notification = await db.Notifications.SingleAsync(x =>
                x.MatchId == matchId && x.UserId == RegularUserId)
        });
        Assert.AreEqual(5, state.Rating.Score);
        Assert.AreEqual("Great teammate", state.Rating.Comment);
        Assert.AreEqual(PlayOn.Common.Enums.NotificationType.RatingReceived, state.Notification.Type);
    }

    [TestMethod]
    public async Task Submit_EmptyMatchId_DoesNotInsertRatings()
    {
        using var client = CreateAuthenticatedClient();

        var response = await PostFormWithTokenAsync(
            client,
            "/Matches/Create",
            "/Ratings/Create",
            new Dictionary<string, string>
            {
                ["MatchId"] = Guid.Empty.ToString()
            });

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var count = await WithDbAsync(db => db.PlayerRatings.CountAsync());
        Assert.AreEqual(0, count);
    }
}
