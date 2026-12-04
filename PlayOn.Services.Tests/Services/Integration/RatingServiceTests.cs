using Microsoft.EntityFrameworkCore;
using PlayOn.Common.EntityConstants;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Ratings.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for RatingServiceTests.</summary>
[TestClass]
public sealed class RatingServiceTests : PlayOnServiceTest
{
    private readonly ApplicationUser rater = TestData.NewUser("Rater");

    private static async Task<(PlayOnDbContext DbContext, IRatingService RatingService)> CreateServicesAsync(IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        return (dbContext, serviceProvider.GetRequiredService<IRatingService>());
    }

    private Match AddCompletedMatch(PlayOnDbContext dbContext, string? title = null, params ApplicationUser[] players)
    {
        var match = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Completed, title: title);
        TestData.AddParticipant(match, rater, ParticipantStatus.Attended);
        foreach (var player in players) TestData.AddParticipant(match, player, ParticipantStatus.Attended);
        dbContext.SaveChanges();
        return match;
    }

    private Match AddMatch(PlayOnDbContext dbContext, DateOnly? date = null, TimeOnly? startsAt = null,
        MatchStatus status = MatchStatus.Open, ApplicationUser? organiser = null, Sport? sport = null,
        Court? court = null, string? title = null, string city = "Sofia", string? venueName = null,
        int minPlayers = 2, int maxPlayers = 4, SkillLevel minSkill = SkillLevel.Beginner,
        SkillLevel maxSkill = SkillLevel.Advanced, int durationMinutes = 60, decimal pricePerPlayer = 10m,
        bool matchDeleted = false, bool venueDeleted = false)
    {
        sport ??= TestData.NewSport();
        court ??= TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date ?? TestData.Today.AddDays(10), startsAt, venueName, city, isDeleted: venueDeleted);
        var match = TestData.NewMatch(organiser ?? TestData.NewUser("Organiser"), sport, court, venue, title,
            status, minPlayers, maxPlayers, minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted);
        dbContext.Matches.Add(match);
        return match;
    }

    private static RatingRequestData Request(Match match, Guid raterId, params RatingEntryRequestData[] entries) => new()
    {
        MatchId = match.Id,
        RaterId = raterId,
        Entries = [.. entries]
    };

    private static RatingEntryRequestData Entry(ApplicationUser user, int score = 4, string? comment = null) => new()
    {
        RatedUserId = user.Id,
        Score = score,
        Comment = comment
    };

    // ---------------- access (GetFormAsync and SubmitAsync) ----------------

    /// <summary>Verifies GetFormAsync UnknownOrDeletedMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetFormAsync_UnknownOrDeletedMatch_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var deleted = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Completed, matchDeleted: true);
        dbContext.SaveChanges();

        ResponseAssert.HasStatus(await ratingService.GetFormAsync(Guid.NewGuid(), rater.Id), ServiceStatus.NotFound);
        ResponseAssert.HasStatus(await ratingService.GetFormAsync(deleted.Id, rater.Id), ServiceStatus.NotFound);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(ParticipantStatus.Joined)]
    [DataRow(ParticipantStatus.NoShow)]
    [DataRow(ParticipantStatus.Waitlisted)]
    /// <summary>Verifies GetFormAsync UserWhoDidNotAttend IsForbidden behavior.</summary>
    [DataRow(ParticipantStatus.Cancelled)]
    public async Task GetFormAsync_UserWhoDidNotAttend_IsForbidden(ParticipantStatus? status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Completed);
        if (status.HasValue)
        {
            TestData.AddParticipant(match, rater, status.Value);
        }
        dbContext.SaveChanges();

        ResponseAssert.HasStatus(await ratingService.GetFormAsync(match.Id, rater.Id), ServiceStatus.Forbidden);
    }

    [TestMethod]
    [DataRow(MatchStatus.Open)]
    [DataRow(MatchStatus.Confirmed)]
    /// <summary>Verifies GetFormAsync MatchThatIsNotCompleted IsAConflict behavior.</summary>
    [DataRow(MatchStatus.Cancelled)]
    public async Task GetFormAsync_MatchThatIsNotCompleted_IsAConflict(MatchStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddMatch(dbContext, TestData.Today.AddDays(-2), status: status);
        TestData.AddParticipant(match, rater, ParticipantStatus.Attended);
        dbContext.SaveChanges();

        ResponseAssert.IsConflict(await ratingService.GetFormAsync(match.Id, rater.Id), RatingMessages.MatchNotCompleted);
    }

    // ---------------- GetFormAsync ----------------

    /// <summary>Verifies GetFormAsync ListsTheOtherPlayersWhoAttended OrderedByName behavior.</summary>
    [TestMethod]
    public async Task GetFormAsync_ListsTheOtherPlayersWhoAttended_OrderedByName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var zoe = TestData.NewUser("Zoe", "Varna");
        var adam = TestData.NewUser("Adam", "Plovdiv");
        var match = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Completed, title: "Derby");
        TestData.AddParticipant(match, rater, ParticipantStatus.Attended);
        TestData.AddParticipant(match, zoe, ParticipantStatus.Attended);
        TestData.AddParticipant(match, adam, ParticipantStatus.Attended);
        TestData.AddParticipant(match, TestData.NewUser("No show"), ParticipantStatus.NoShow);
        TestData.AddParticipant(match, TestData.NewUser("Left"), ParticipantStatus.Cancelled);
        TestData.AddParticipant(match, TestData.NewUser("Waiting"), ParticipantStatus.Waitlisted);
        dbContext.SaveChanges();

        var response = await ratingService.GetFormAsync(match.Id, rater.Id);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData.MatchId);
        Assert.AreEqual("Derby", response.ResponseData.MatchTitle);
        CollectionAssert.AreEqual(new[] { "Adam", "Zoe" }, response.ResponseData.Players.Select(x => x.DisplayName).ToList());
        Assert.AreEqual(adam.Id, response.ResponseData.Players[0].UserId);
        Assert.AreEqual("Plovdiv", response.ResponseData.Players[0].City);
    }

    /// <summary>Verifies GetFormAsync LeavesOutPlayersTheRaterAlreadyRated behavior.</summary>
    [TestMethod]
    public async Task GetFormAsync_LeavesOutPlayersTheRaterAlreadyRated()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var rated = TestData.NewUser("Rated");
        var open = TestData.NewUser("Open");
        var match = AddCompletedMatch(dbContext, null, rated, open);
        TestData.NewRating(match, rater, rated);
        TestData.NewRating(match, open, rater); // ratings of other raters do not matter
        dbContext.SaveChanges();

        var response = await ratingService.GetFormAsync(match.Id, rater.Id);

        CollectionAssert.AreEqual(new[] { "Open" }, response.ResponseData.Players.Select(x => x.DisplayName).ToList());
    }

    /// <summary>Verifies GetFormAsync RatingsOfOtherMatchesDoNotHidePlayers behavior.</summary>
    [TestMethod]
    public async Task GetFormAsync_RatingsOfOtherMatchesDoNotHidePlayers()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser("Player");
        var match = AddCompletedMatch(dbContext, null, player);
        var otherMatch = AddCompletedMatch(dbContext, null, player);
        TestData.NewRating(otherMatch, rater, player);
        dbContext.SaveChanges();

        var response = await ratingService.GetFormAsync(match.Id, rater.Id);

        Assert.AreEqual(1, response.ResponseData.Players.Count);
    }

    /// <summary>Verifies GetFormAsync WhenThereIsNobodyLeftToRate ReturnsAnEmptyList behavior.</summary>
    [TestMethod]
    public async Task GetFormAsync_WhenThereIsNobodyLeftToRate_ReturnsAnEmptyList()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddCompletedMatch(dbContext);

        var response = await ratingService.GetFormAsync(match.Id, rater.Id);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(0, response.ResponseData.Players.Count);
    }

    // ---------------- SubmitAsync: validation ----------------

    /// <summary>Verifies SubmitAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => ratingService.SubmitAsync(null!));
    }

    /// <summary>Verifies SubmitAsync NoEntries IsRejected behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_NoEntries_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddCompletedMatch(dbContext);

        var response = await ratingService.SubmitAsync(Request(match, rater.Id));

        ResponseAssert.IsInvalid(response, RatingMessages.NothingToRate, FormMembers.Players);
    }

    /// <summary>Verifies SubmitAsync AppliesTheSameAccessRulesAsTheForm behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_AppliesTheSameAccessRulesAsTheForm()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var service = ratingService;
        var unknown = Request(AddCompletedMatch(dbContext, null, player), rater.Id, Entry(player));
        unknown.MatchId = Guid.NewGuid();
        var didNotAttend = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Completed);
        var notCompleted = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Open);
        TestData.AddParticipant(notCompleted, rater, ParticipantStatus.Attended);
        dbContext.SaveChanges();

        ResponseAssert.HasStatus(await service.SubmitAsync(unknown), ServiceStatus.NotFound);
        ResponseAssert.HasStatus(
            await service.SubmitAsync(Request(didNotAttend, rater.Id, Entry(player))), ServiceStatus.Forbidden);
        ResponseAssert.IsConflict(
            await service.SubmitAsync(Request(notCompleted, rater.Id, Entry(player))), RatingMessages.MatchNotCompleted);
        Assert.AreEqual(0, await dbContext.PlayerRatings.AsNoTracking().CountAsync());
        Assert.AreEqual(0, await dbContext.Notifications.AsNoTracking().CountAsync());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    /// <summary>Verifies SubmitAsync ScoreOutsideTheRange IsRejected behavior.</summary>
    [DataRow(6)]
    public async Task SubmitAsync_ScoreOutsideTheRange_IsRejected(int score)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);

        var response = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player, score)));

        ResponseAssert.IsInvalid(
            response,
            string.Format(RatingMessages.ScoreRangeFormat, PlayerRatingConstants.MinRatingScore, PlayerRatingConstants.MaxRatingScore),
            string.Format(FormMembers.RatingScoreFormat, 0));
        Assert.AreEqual(0, dbContext.PlayerRatings.AsNoTracking().Count());
    }

    [TestMethod]
    [DataRow(1)]
    /// <summary>Verifies SubmitAsync ScoresAtTheLimits AreAccepted behavior.</summary>
    [DataRow(5)]
    public async Task SubmitAsync_ScoresAtTheLimits_AreAccepted(int score)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);

        ResponseAssert.IsSuccess(await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player, score))));
    }

    /// <summary>Verifies SubmitAsync CommentThatIsTooLong IsRejected behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_CommentThatIsTooLong_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);
        var comment = new string('x', PlayerRatingConstants.CommentMaxLength + 1);

        var response = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player, 4, comment)));

        ResponseAssert.IsInvalid(
            response,
            string.Format(RatingMessages.CommentMaxLengthFormat, PlayerRatingConstants.CommentMaxLength),
            string.Format(FormMembers.RatingCommentFormat, 0));
    }

    /// <summary>Verifies SubmitAsync CommentOfTheMaximumLengthAfterTrimming IsAccepted behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_CommentOfTheMaximumLengthAfterTrimming_IsAccepted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);
        var comment = $"  {new string('x', PlayerRatingConstants.CommentMaxLength)}  ";

        ResponseAssert.IsSuccess(await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player, 4, comment))));
    }

    /// <summary>Verifies SubmitAsync PlayerWhoCannotBeRated IsRejected behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_PlayerWhoCannotBeRated_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var absent = TestData.NewUser("Absent");
        var match = AddMatch(dbContext, TestData.Today.AddDays(-2), status: MatchStatus.Completed);
        TestData.AddParticipant(match, rater, ParticipantStatus.Attended);
        TestData.AddParticipant(match, absent, ParticipantStatus.NoShow);
        dbContext.SaveChanges();
        var stranger = TestData.NewUser();
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();

        var asNoShow = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(absent)));
        var asStranger = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(stranger)));
        var asYourself = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(rater)));
        var emptyId = await ratingService.SubmitAsync(Request(match, rater.Id, new RatingEntryRequestData { RatedUserId = Guid.Empty, Score = 3 }));

        foreach (var response in new[] { asNoShow, asStranger, asYourself, emptyId })
        {
            ResponseAssert.IsInvalid(response, RatingMessages.PlayerNotRatable, string.Format(FormMembers.RatingScoreFormat, 0));
        }
    }

    /// <summary>Verifies SubmitAsync PlayerThatWasAlreadyRated IsRejected behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_PlayerThatWasAlreadyRated_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);
        TestData.NewRating(match, rater, player);
        dbContext.SaveChanges();

        var response = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player)));

        ResponseAssert.IsInvalid(response, RatingMessages.PlayerNotRatable);
    }

    /// <summary>Verifies SubmitAsync SamePlayerTwiceInOneRequest IsRejected behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_SamePlayerTwiceInOneRequest_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);

        var response = await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player, 3), Entry(player, 5)));

        ResponseAssert.IsInvalid(response, RatingMessages.PlayerNotRatable, string.Format(FormMembers.RatingScoreFormat, 1));
        Assert.AreEqual(0, dbContext.PlayerRatings.AsNoTracking().Count(), "Nothing is saved when one entry is wrong.");
    }

    /// <summary>Verifies SubmitAsync ReportsEveryProblemOfEveryEntry behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_ReportsEveryProblemOfEveryEntry()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var first = TestData.NewUser();
        var second = TestData.NewUser();
        var stranger = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, first, second);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();

        var response = await ratingService.SubmitAsync(Request(
            match, rater.Id, Entry(first, 9), Entry(second, 0), Entry(stranger, 3)));

        ResponseAssert.HasStatus(response, ServiceStatus.InvalidInput);
        var members = response.Errors.SelectMany(x => x.MemberNames).ToList();
        CollectionAssert.AreEquivalent(
            new[]
            {
                string.Format(FormMembers.RatingScoreFormat, 0),
                string.Format(FormMembers.RatingScoreFormat, 1),
                string.Format(FormMembers.RatingScoreFormat, 2)
            },
            members);
    }

    // ---------------- SubmitAsync: outcome ----------------

    /// <summary>Verifies SubmitAsync SavesTheRatingsAndReturnsTheirNumber behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_SavesTheRatingsAndReturnsTheirNumber()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var first = TestData.NewUser();
        var second = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, first, second);

        var response = await ratingService.SubmitAsync(Request(
            match, rater.Id, Entry(first, 5, "  Great teammate  "), Entry(second, 2)));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(2, response.ResponseData);
        var ratings = dbContext.PlayerRatings.AsNoTracking().ToList();
        Assert.AreEqual(2, ratings.Count);
        var firstRating = ratings.Single(x => x.RatedUserId == first.Id);
        Assert.AreEqual(match.Id, firstRating.MatchId);
        Assert.AreEqual(rater.Id, firstRating.RaterId);
        Assert.AreEqual(5, firstRating.Score);
        Assert.AreEqual("Great teammate", firstRating.Comment);
        Assert.IsFalse(firstRating.IsHidden);
        Assert.AreEqual(2, ratings.Single(x => x.RatedUserId == second.Id).Score);
        Assert.AreEqual(2, await dbContext.PlayerRatings.AsNoTracking().CountAsync());
        Assert.AreEqual(2, await dbContext.Notifications.AsNoTracking().CountAsync());
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    /// <summary>Verifies SubmitAsync BlankComment IsStoredAsNothing behavior.</summary>
    [DataRow("   ")]
    public async Task SubmitAsync_BlankComment_IsStoredAsNothing(string? comment)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var player = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, player);

        await ratingService.SubmitAsync(Request(match, rater.Id, Entry(player, 4, comment)));

        Assert.IsNull(dbContext.PlayerRatings.AsNoTracking().Single().Comment);
    }

    /// <summary>Verifies SubmitAsync NotifiesEveryRatedPlayer behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_NotifiesEveryRatedPlayer()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var first = TestData.NewUser();
        var second = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, "Derby", first, second);

        await ratingService.SubmitAsync(Request(match, rater.Id, Entry(first), Entry(second)));

        var notifications = dbContext.Notifications.AsNoTracking().ToList();
        CollectionAssert.AreEquivalent(new[] { first.Id, second.Id }, notifications.Select(x => x.UserId).ToList());
        foreach (var notification in notifications)
        {
            Assert.AreEqual(NotificationType.RatingReceived, notification.Type);
            Assert.AreEqual(string.Format(RatingMessages.ReceivedNotificationFormat, "Derby"), notification.Message);
            Assert.AreEqual(match.Id, notification.MatchId);
            Assert.AreEqual(scope.ServiceProvider.GetRequiredService<TestTimeProvider>().LocalNow, notification.CreatedOn);
            Assert.IsFalse(notification.IsRead);
        }
    }

    /// <summary>Verifies SubmitAsync CanBeDoneInSeveralSteps ForTheRemainingPlayers behavior.</summary>
    [TestMethod]
    public async Task SubmitAsync_CanBeDoneInSeveralSteps_ForTheRemainingPlayers()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, ratingService) = await CreateServicesAsync(scope.ServiceProvider);
        var first = TestData.NewUser();
        var second = TestData.NewUser();
        var match = AddCompletedMatch(dbContext, null, first, second);
        var service = ratingService;

        ResponseAssert.IsSuccess(await service.SubmitAsync(Request(match, rater.Id, Entry(first))));
        ResponseAssert.IsSuccess(await service.SubmitAsync(Request(match, rater.Id, Entry(second))));
        ResponseAssert.IsInvalid(await service.SubmitAsync(Request(match, rater.Id, Entry(first))), RatingMessages.PlayerNotRatable);

        Assert.AreEqual(2, dbContext.PlayerRatings.AsNoTracking().Count());
    }
}
