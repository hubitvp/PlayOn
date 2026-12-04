using MockQueryable;
using Moq;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Attendance.RequestData;
using PlayOn.Services.Tests.Substitutes;
using DataModels = PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class AttendanceServiceTests
{
    [TestMethod]
    public async Task GetAsync_WhenMatchIdIsEmpty_ReturnsNotFoundWithoutRepositoryCalls()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetAsync(Guid.Empty, Guid.NewGuid(), actorIsAdmin: true);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutQueryingMatch()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new AttendanceRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenAttendanceEntriesAreEmpty_ReturnsInvalidInputWithoutRepositoryCalls()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new AttendanceRequestData
        {
            MatchId = Guid.NewGuid(),
            ActorId = Guid.NewGuid(),
            Entries = []
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            It.IsAny<System.Data.IsolationLevel>(),
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Guid>>>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenMatchDisappearsAfterAccessCheck_ReturnsNotFound()
    {
        var match = ModelFactory.CreateMatch(31, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Mock.SetupSequence(x => x.Query(It.IsAny<bool>()))
            .Returns(new[] { match }.BuildMock())
            .Returns(Array.Empty<DataModels.Match>().BuildMock());
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new AttendanceRequestData
        {
            MatchId = match.Id,
            ActorId = match.OrganiserId,
            Entries = [new AttendanceEntryRequestData { UserId = Guid.NewGuid(), Attended = true }]
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        notifications.Mock.Verify(x => x.AddRangeAsync(
            It.IsAny<IEnumerable<DataModels.Notification>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenValidAttendanceIsReturnedByRepositories_UpdatesParticipantsAndCompletesMatch()
    {
        var match = ModelFactory.CreateMatch(32, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var attended = ModelFactory.AddParticipant(match, 33, PlayOn.Common.Enums.ParticipantStatus.Joined);
        var absent = ModelFactory.AddParticipant(match, 34, PlayOn.Common.Enums.ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(attended, absent);
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        users.Returns(attended.User, absent.User);
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 11, 8, 12, 0, 0)));

        var result = await service.SubmitAsync(new AttendanceRequestData
        {
            MatchId = match.Id,
            ActorId = match.OrganiserId,
            Entries =
            [
                new AttendanceEntryRequestData { UserId = attended.UserId, Attended = true },
                new AttendanceEntryRequestData { UserId = absent.UserId, Attended = false }
            ]
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData);
        Assert.AreEqual(PlayOn.Common.Enums.MatchStatus.Completed, match.Status);
        Assert.AreEqual(PlayOn.Common.Enums.ParticipantStatus.Attended, attended.Status);
        Assert.AreEqual(PlayOn.Common.Enums.ParticipantStatus.NoShow, absent.Status);
        Assert.AreEqual(1, attended.User.MatchesPlayed);
        notifications.Mock.Verify(x => x.AddRangeAsync(
            It.Is<IEnumerable<DataModels.Notification>>(items => items.Count() == 1
                && items.Single().UserId == absent.UserId),
            It.IsAny<CancellationToken>()), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task GetAsync_WhenRepositoryReturnsEndedMatchAndJoinedPlayers_ReturnsAttendanceSheet()
    {
        var match = ModelFactory.CreateMatch(35, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var player = ModelFactory.AddParticipant(match, 36, PlayOn.Common.Enums.ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(player);
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 11, 8, 12, 0, 0)));

        var result = await service.GetAsync(match.Id, match.OrganiserId, actorIsAdmin: false);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData.MatchId);
        Assert.AreEqual(player.UserId, result.ResponseData.Players.Single().UserId);
        Assert.AreEqual(player.User.DisplayName, result.ResponseData.Players.Single().DisplayName);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenRepositoryReturnsUnmarkedJoinedPlayer_ReturnsValidationFailure()
    {
        var match = ModelFactory.CreateMatch(37, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var marked = ModelFactory.AddParticipant(match, 38, PlayOn.Common.Enums.ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 39, PlayOn.Common.Enums.ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(marked, match.Participants.Last());
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 11, 8, 12, 0, 0)));

        var result = await service.SubmitAsync(new AttendanceRequestData
        {
            MatchId = match.Id,
            ActorId = match.OrganiserId,
            Entries = [new AttendanceEntryRequestData { UserId = marked.UserId, Attended = true }]
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
        notifications.Mock.Verify(x => x.AddRangeAsync(
            It.IsAny<IEnumerable<DataModels.Notification>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task GetAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetAsync(ModelFactory.Id(77), ModelFactory.Id(78), actorIsAdmin: false);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        participants.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetAsync_WhenActorIsNotOrganiserOrAdmin_ReturnsForbidden()
    {
        var match = ModelFactory.CreateMatch(69, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetAsync(match.Id, ModelFactory.Id(70), actorIsAdmin: false);

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
        participants.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    [DataRow("cancelled", ServiceStatus.Conflict)]
    [DataRow("completed", ServiceStatus.Conflict)]
    [DataRow("not-ended", ServiceStatus.Conflict)]
    public async Task GetAsync_WhenMatchCannotHaveAttendanceRecorded_ReturnsConflict(string scenario, ServiceStatus expectedStatus)
    {
        var status = scenario == "cancelled"
            ? PlayOn.Common.Enums.MatchStatus.Cancelled
            : scenario == "completed"
                ? PlayOn.Common.Enums.MatchStatus.Completed
                : PlayOn.Common.Enums.MatchStatus.Confirmed;
        var match = ModelFactory.CreateMatch(71, status);
        var now = scenario == "not-ended"
            ? ModelFactory.SampleNow
            : ModelFactory.SampleDate.ToDateTime(new TimeOnly(23, 0));
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, new TestTimeProvider(now));

        var result = await service.GetAsync(match.Id, match.OrganiserId, actorIsAdmin: false);

        Assert.AreEqual(expectedStatus, result.Status, scenario);
        participants.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenActorIsNotOrganiserOrAdmin_ReturnsForbiddenWithoutLoadingParticipants()
    {
        var match = ModelFactory.CreateMatch(72, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.SubmitAsync(new AttendanceRequestData
        {
            MatchId = match.Id,
            ActorId = ModelFactory.Id(73),
            Entries = [new AttendanceEntryRequestData { UserId = ModelFactory.Id(74), Attended = true }]
        });

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
        participants.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task SubmitAsync_WhenSavingHasConcurrencyConflict_ReturnsConflict()
    {
        var match = ModelFactory.CreateMatch(75, PlayOn.Common.Enums.MatchStatus.Confirmed);
        var participant = ModelFactory.AddParticipant(match, 76, PlayOn.Common.Enums.ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        matches.Mock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException());
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(participant);
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        users.Returns(participant.User);
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new AttendanceService(matches.Mock.Object, participants.Mock.Object,
            users.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleDate.ToDateTime(new TimeOnly(23, 0))));

        var result = await service.SubmitAsync(new AttendanceRequestData
        {
            MatchId = match.Id,
            ActorId = match.OrganiserId,
            Entries = [new AttendanceEntryRequestData { UserId = participant.UserId, Attended = true }]
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        Assert.AreEqual(PlayOn.Common.Enums.ParticipantStatus.Attended, participant.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
