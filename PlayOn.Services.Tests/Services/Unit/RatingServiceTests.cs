using Moq;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Ratings.RequestData;
using PlayOn.Services.Tests.Substitutes;
using DataModels = PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class RatingServiceTests
{
    [TestMethod]
    public async Task SubmitAsync_WhenNoEntriesAreProvided_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new RatingRequestData
        {
            MatchId = Guid.NewGuid(),
            RaterId = Guid.NewGuid()
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenMatchIdIsEmpty_ReturnsValidationFailureBeforeQueryingMatch()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new RatingRequestData
        {
            MatchId = Guid.Empty,
            RaterId = Guid.NewGuid(),
            Entries = [new RatingEntryRequestData { RatedUserId = Guid.NewGuid(), Score = 3 }]
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetFormAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetFormAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task GetFormAsync_WhenAttendedPlayersAreReturned_ListsPlayersNotYetRated()
    {
        var match = ModelFactory.CreateMatch(121, PlayOn.Common.Enums.MatchStatus.Completed);
        var rater = ModelFactory.AddParticipant(match, 122, PlayOn.Common.Enums.ParticipantStatus.Attended);
        var ratedPlayer = ModelFactory.AddParticipant(match, 123, PlayOn.Common.Enums.ParticipantStatus.Attended,
            displayName: "Taylor Player");
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(rater, ratedPlayer);
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetFormAsync(match.Id, rater.UserId);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData.MatchId);
        Assert.AreEqual(match.Title, result.ResponseData.MatchTitle);
        Assert.AreEqual(ratedPlayer.UserId, result.ResponseData.Players.Single().UserId);
        Assert.AreEqual("Taylor Player", result.ResponseData.Players.Single().DisplayName);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenRequestAndRepositoryRowsAreValid_SavesRatingAndNotification()
    {
        var match = ModelFactory.CreateMatch(124, PlayOn.Common.Enums.MatchStatus.Completed);
        var rater = ModelFactory.AddParticipant(match, 125, PlayOn.Common.Enums.ParticipantStatus.Attended);
        var ratedPlayer = ModelFactory.AddParticipant(match, 126, PlayOn.Common.Enums.ParticipantStatus.Attended);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(rater, ratedPlayer);
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.SubmitAsync(new RatingRequestData
        {
            MatchId = match.Id,
            RaterId = rater.UserId,
            Entries =
            [
                new RatingEntryRequestData
                {
                    RatedUserId = ratedPlayer.UserId,
                    Score = 5,
                    Comment = "Great game"
                }
            ]
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.ResponseData);
        ratings.Mock.Verify(x => x.AddRangeAsync(
            It.Is<IEnumerable<DataModels.PlayerRating>>(items => items.Single().RatedUserId == ratedPlayer.UserId
                && items.Single().Score == 5
                && items.Single().Comment == "Great game"),
            It.IsAny<CancellationToken>()), Times.Once);
        notifications.Mock.Verify(x => x.AddRangeAsync(
            It.Is<IEnumerable<DataModels.Notification>>(items => items.Single().UserId == ratedPlayer.UserId
                && items.Single().Type == PlayOn.Common.Enums.NotificationType.RatingReceived),
            It.IsAny<CancellationToken>()), Times.Once);
        ratings.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task GetFormAsync_WhenRaterDidNotAttend_ReturnsForbidden()
    {
        var match = ModelFactory.CreateMatch(127, PlayOn.Common.Enums.MatchStatus.Completed);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetFormAsync(match.Id, ModelFactory.Id(128));

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
        ratings.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetFormAsync_WhenMatchIsNotCompleted_ReturnsConflictForAttendee()
    {
        var match = ModelFactory.CreateMatch(129, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var rater = ModelFactory.AddParticipant(match, 130, PlayOn.Common.Enums.ParticipantStatus.Attended);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(rater);
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetFormAsync(match.Id, rater.UserId);

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        ratings.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenRaterDidNotAttend_ReturnsForbidden()
    {
        var match = ModelFactory.CreateMatch(134, PlayOn.Common.Enums.MatchStatus.Completed);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new RatingRequestData
        {
            MatchId = match.Id,
            RaterId = ModelFactory.Id(135),
            Entries = [new RatingEntryRequestData { RatedUserId = ModelFactory.Id(136), Score = 5 }]
        });

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
        ratings.Mock.Verify(x => x.AddRangeAsync(It.IsAny<IEnumerable<DataModels.PlayerRating>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("score")]
    [DataRow("comment")]
    [DataRow("not-ratable")]
    [DataRow("duplicate")]
    public async Task SubmitAsync_WhenEntryIsInvalid_ReturnsValidationFailureWithoutSaving(string scenario)
    {
        var match = ModelFactory.CreateMatch(131, PlayOn.Common.Enums.MatchStatus.Completed);
        var rater = ModelFactory.AddParticipant(match, 132, PlayOn.Common.Enums.ParticipantStatus.Attended);
        var ratedPlayer = ModelFactory.AddParticipant(match, 133, PlayOn.Common.Enums.ParticipantStatus.Attended);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(rater, ratedPlayer);
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new RatingService(matches.Mock.Object, participants.Mock.Object,
            ratings.Mock.Object, notifications.Mock.Object, TimeProvider.System);
        var entry = new RatingEntryRequestData
        {
            RatedUserId = scenario == "not-ratable" ? ModelFactory.Id(137) : ratedPlayer.UserId,
            Score = scenario == "score" ? 6 : 5,
            Comment = scenario == "comment" ? new string('x', 1000) : ""
        };
        IReadOnlyList<RatingEntryRequestData> entries = scenario == "duplicate"
            ? [entry, new RatingEntryRequestData { RatedUserId = ratedPlayer.UserId, Score = 5 }]
            : [entry];

        var result = await service.SubmitAsync(new RatingRequestData
        {
            MatchId = match.Id,
            RaterId = rater.UserId,
            Entries = entries.ToList()
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, scenario);
        ratings.Mock.Verify(x => x.AddRangeAsync(It.IsAny<IEnumerable<DataModels.PlayerRating>>(), It.IsAny<CancellationToken>()), Times.Never);
        ratings.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
