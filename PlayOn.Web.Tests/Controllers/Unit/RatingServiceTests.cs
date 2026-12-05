using PlayOn.Common.EntityConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Ratings.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class RatingServiceTests
{
    private sealed class Fixture
    {
        public Fixture(MatchScenario scenario, IEnumerable<PlayerRating>? ratings = null)
        {
            Scenario = scenario;
            Matches = new RepositoryMock<Match>(new[] { scenario.Match });
            Participants = new RepositoryMock<MatchParticipant>(scenario.Participants);
            Ratings = new RepositoryMock<PlayerRating>(ratings);
            Notifications = new RepositoryMock<Notification>();
            Sut = new RatingService(
                Matches.Object, Participants.Object, Ratings.Object, Notifications.Object, Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public MatchScenario Scenario { get; }

        public RepositoryMock<Match> Matches { get; }

        public RepositoryMock<MatchParticipant> Participants { get; }

        public RepositoryMock<PlayerRating> Ratings { get; }

        public RepositoryMock<Notification> Notifications { get; }

        public RatingService Sut { get; }
    }

    private static MatchScenario CompletedMatch(string title = "Finished game")
        => new(new TestClock().Today.AddDays(-2), status: MatchStatus.Completed, title: title);

    private static RatingRequestData Request(Guid matchId, Guid raterId, params RatingEntryRequestData[] entries)
        => new() { MatchId = matchId, RaterId = raterId, Entries = entries.ToList() };

    private static RatingEntryRequestData Entry(Guid ratedUserId, int score = 4, string? comment = null)
        => new() { RatedUserId = ratedUserId, Score = score, Comment = comment };

    // ---------- GetFormAsync ----------

    [TestMethod]
    public async Task GetFormAsync_UnknownMatch_ReturnsNotFound()
    {
        var f = new Fixture(CompletedMatch());

        var response = await f.Sut.GetFormAsync(Guid.NewGuid(), Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetFormAsync_DeletedMatch_ReturnsNotFound()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        s.Match.IsDeleted = true;
        var f = new Fixture(s);

        var response = await f.Sut.GetFormAsync(s.Match.Id, rater.UserId);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetFormAsync_UserWhoDidNotAttend_ReturnsForbidden()
    {
        var s = CompletedMatch();
        var noShow = s.AddParticipant(ParticipantStatus.NoShow);
        var f = new Fixture(s);

        var response = await f.Sut.GetFormAsync(s.Match.Id, noShow.UserId);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
    }

    [TestMethod]
    public async Task GetFormAsync_MatchNotCompleted_ReturnsConflict()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(-2), status: MatchStatus.Confirmed);
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.GetFormAsync(s.Match.Id, rater.UserId);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(RatingMessages.MatchNotCompleted, response);
    }

    [TestMethod]
    public async Task GetFormAsync_ListsAttendedPlayersExceptTheRaterAndAlreadyRatedOnes_ByName()
    {
        var s = CompletedMatch("Cup final");
        var rater = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Rater"));
        var zoe = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Zoe", "Varna"));
        var adam = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Adam", "Sofia"));
        var alreadyRated = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Rated before"));
        s.AddParticipant(ParticipantStatus.NoShow, TestData.NewUser("Absent"));
        s.AddParticipant(ParticipantStatus.Cancelled, TestData.NewUser("Left"));
        var existing = TestData.NewRating(s.Match, rater.User, alreadyRated.User);
        var f = new Fixture(s, new[] { existing });

        var response = await f.Sut.GetFormAsync(s.Match.Id, rater.UserId);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(s.Match.Id, response.ResponseData.MatchId);
        Assert.AreEqual("Cup final", response.ResponseData.MatchTitle);
        CollectionAssert.AreEqual(
            new[] { "Adam", "Zoe" },
            response.ResponseData.Players.Select(x => x.DisplayName).ToList());
        Assert.AreEqual("Sofia", response.ResponseData.Players[0].City);
    }

    [TestMethod]
    public async Task GetFormAsync_RatingsGivenByOthersDoNotHidePlayers()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Rater"));
        var other = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Other"));
        var third = s.AddParticipant(ParticipantStatus.Attended, TestData.NewUser("Third"));
        var byOther = TestData.NewRating(s.Match, other.User, third.User);
        var f = new Fixture(s, new[] { byOther });

        var response = await f.Sut.GetFormAsync(s.Match.Id, rater.UserId);

        Assert.AreEqual(2, response.ResponseData.Players.Count);
    }

    // ---------- SubmitAsync ----------

    [TestMethod]
    public async Task SubmitAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture(CompletedMatch());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.SubmitAsync(null!));
    }

    [TestMethod]
    public async Task SubmitAsync_NoEntries_ReturnsFailureOnThePlayersMember()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(RatingMessages.NothingToRate, response);
        ResponseAssert.HasErrorOnMember(FormMembers.Players, response);
    }

    [TestMethod]
    public async Task SubmitAsync_UserWhoDidNotAttend_ReturnsForbiddenAndWritesNothing()
    {
        var s = CompletedMatch();
        var absent = s.AddParticipant(ParticipantStatus.NoShow);
        var other = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, absent.UserId, Entry(other.UserId)));

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
        Assert.AreEqual(0, f.Ratings.Added.Count);
        Assert.AreEqual(0, f.Ratings.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_UnknownMatch_ReturnsNotFound()
    {
        var f = new Fixture(CompletedMatch());

        var response = await f.Sut.SubmitAsync(Request(Guid.NewGuid(), Guid.NewGuid(), Entry(Guid.NewGuid())));

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task SubmitAsync_MatchNotCompleted_ReturnsConflict()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(-1), status: MatchStatus.Open);
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var other = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(other.UserId)));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(RatingMessages.MatchNotCompleted, response);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(0)]
    [DataRow(1000)]
    public async Task SubmitAsync_ScoreOutsideTheAllowedRange_ReturnsFailureOnTheScoreMember(int offsetFromRange)
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var other = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);
        var score = offsetFromRange < 0
            ? PlayerRatingConstants.MinRatingScore - 1
            : offsetFromRange == 0 ? PlayerRatingConstants.MaxRatingScore + 1 : offsetFromRange;

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(other.UserId, score)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasErrorOnMember(string.Format(FormMembers.RatingScoreFormat, 0), response);
        Assert.AreEqual(0, f.Ratings.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_CommentTooLong_ReturnsFailureOnTheCommentMember()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var other = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);
        var comment = new string('x', PlayerRatingConstants.CommentMaxLength + 1);

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(other.UserId, 4, comment)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasErrorOnMember(string.Format(FormMembers.RatingCommentFormat, 0), response);
    }

    [TestMethod]
    public async Task SubmitAsync_RatingYourself_IsRejected()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(rater.UserId)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(RatingMessages.PlayerNotRatable, response);
    }

    [TestMethod]
    public async Task SubmitAsync_PlayerWhoDidNotAttendOrIsUnknown_IsRejected()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var absent = s.AddParticipant(ParticipantStatus.NoShow);
        var f = new Fixture(s);

        var absentResponse = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(absent.UserId)));
        var unknownResponse = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(Guid.NewGuid())));
        var emptyIdResponse = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(Guid.Empty)));

        foreach (var response in new[] { absentResponse, unknownResponse, emptyIdResponse })
        {
            ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
            ResponseAssert.HasError(RatingMessages.PlayerNotRatable, response);
        }
    }

    [TestMethod]
    public async Task SubmitAsync_PlayerAlreadyRatedByTheRater_IsRejected()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var other = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s, new[] { TestData.NewRating(s.Match, rater.User, other.User) });

        var response = await f.Sut.SubmitAsync(Request(s.Match.Id, rater.UserId, Entry(other.UserId)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(RatingMessages.PlayerNotRatable, response);
        Assert.AreEqual(0, f.Ratings.SaveCount);
    }

    [TestMethod]
    public async Task SubmitAsync_SamePlayerTwiceInOneRequest_FlagsTheSecondEntryAndWritesNothing()
    {
        var s = CompletedMatch();
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var other = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(
            Request(s.Match.Id, rater.UserId, Entry(other.UserId), Entry(other.UserId)));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasErrorOnMember(string.Format(FormMembers.RatingScoreFormat, 1), response);
        Assert.AreEqual(0, f.Ratings.Added.Count);
        Assert.AreEqual(0, f.Notifications.Added.Count);
    }

    [TestMethod]
    public async Task SubmitAsync_ValidEntries_AddsRatingsAndNotificationsAndSavesOnce()
    {
        var s = CompletedMatch("Cup final");
        var rater = s.AddParticipant(ParticipantStatus.Attended);
        var anna = s.AddParticipant(ParticipantStatus.Attended);
        var boris = s.AddParticipant(ParticipantStatus.Attended);
        var f = new Fixture(s);

        var response = await f.Sut.SubmitAsync(Request(
            s.Match.Id,
            rater.UserId,
            Entry(anna.UserId, PlayerRatingConstants.MaxRatingScore, "  Great teammate  "),
            Entry(boris.UserId, PlayerRatingConstants.MinRatingScore, "   ")));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(2, response.ResponseData);

        Assert.AreEqual(2, f.Ratings.Added.Count);
        var forAnna = f.Ratings.Added.Single(x => x.RatedUserId == anna.UserId);
        Assert.AreEqual(s.Match.Id, forAnna.MatchId);
        Assert.AreEqual(rater.UserId, forAnna.RaterId);
        Assert.AreEqual(PlayerRatingConstants.MaxRatingScore, forAnna.Score);
        Assert.AreEqual("Great teammate", forAnna.Comment);
        Assert.IsFalse(forAnna.IsHidden);
        Assert.IsNull(f.Ratings.Added.Single(x => x.RatedUserId == boris.UserId).Comment);

        Assert.AreEqual(2, f.Notifications.Added.Count);
        Assert.IsTrue(f.Notifications.Added.All(n =>
            n.Type == NotificationType.RatingReceived
            && n.MatchId == s.Match.Id
            && !n.IsRead
            && n.CreatedOn == f.Clock.Now
            && n.Message == string.Format(RatingMessages.ReceivedNotificationFormat, "Cup final")));
        CollectionAssert.AreEquivalent(
            new[] { anna.UserId, boris.UserId },
            f.Notifications.Added.Select(n => n.UserId).ToList());

        Assert.AreEqual(1, f.Ratings.SaveCount);
    }
}
