using Microsoft.EntityFrameworkCore;
using MockQueryable;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.RequestData;
using PlayOn.Services.Tests.Substitutes;
using System.Data;
using DataModels = PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class ParticipationServiceTests
{
    [TestMethod]
    public async Task JoinAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        matches.Mock.Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((IsolationLevel _, Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>> operation, CancellationToken token)
                => operation(token));
        var service = new ParticipationService(matches.Mock.Object, participants.Mock.Object,
            preferences.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.JoinAsync(new ParticipationRequestData
        {
            MatchId = Guid.NewGuid(),
            UserId = Guid.NewGuid()
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            IsolationLevel.Serializable,
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        matches.Mock.Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((IsolationLevel _, Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>> operation, CancellationToken token)
                => operation(token));
        var service = new ParticipationService(matches.Mock.Object, participants.Mock.Object,
            preferences.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.LeaveAsync(new ParticipationRequestData
        {
            MatchId = Guid.NewGuid(),
            UserId = Guid.NewGuid()
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            IsolationLevel.Serializable,
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>>>(),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenUserHasNoParticipations_ReturnsEmptyPage()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new ParticipationService(matches.Mock.Object, participants.Mock.Object,
            preferences.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Guid.NewGuid() }, new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutQueryingRepositories()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new ParticipationService(matches.Mock.Object, participants.Mock.Object,
            preferences.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Guid.Empty },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.IsTrue(result.Errors.Any());
        participants.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryReturnsUpcomingParticipation_ProjectsMatchDetails()
    {
        var match = CreateMatch();
        var sport = ModelFactory.CreateSport(161, name: "Tennis");
        match.Event!.Sport = sport;
        match.Event.SportId = sport.Id;
        var participant = ModelFactory.AddParticipant(match, 162, ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(participant);
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = participant.UserId, Tab = MyMatchesTab.Upcoming },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        var item = result.ResponseData.PageItems.Single();
        Assert.AreEqual(match.Id, item.Id);
        Assert.AreEqual("Tennis", item.SportName);
        Assert.AreEqual(match.Event.Venue.Name, item.VenueName);
        Assert.IsFalse(item.IsOrganiser);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryReturnsWaitlistedParticipation_IncludesItInWaitlistTab()
    {
        var match = CreateMatch();
        var sport = ModelFactory.CreateSport(167, name: "Tennis");
        match.Event!.Sport = sport;
        match.Event.SportId = sport.Id;
        var participant = ModelFactory.AddParticipant(match, 168, ParticipantStatus.Waitlisted);
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(participant);
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = participant.UserId, Tab = MyMatchesTab.Waitlist },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        var item = result.ResponseData.PageItems.Single();
        Assert.AreEqual(match.Id, item.Id);
        Assert.AreEqual(ParticipantStatus.Waitlisted, item.Status);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryReturnsPastAttendedMatch_IncludesItInPastTab()
    {
        var match = CreateMatch(MatchStatus.Completed);
        var sport = ModelFactory.CreateSport(165, name: "Tennis");
        match.Event!.Sport = sport;
        match.Event.SportId = sport.Id;
        match.Event.Venue.Date = new DateOnly(2034, 12, 31);
        var participant = ModelFactory.AddParticipant(match, 163, ParticipantStatus.Attended);
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(participant);
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = participant.UserId, Tab = MyMatchesTab.Past },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData.PageItems.Single().Id);
        Assert.AreEqual(ParticipantStatus.Attended, result.ResponseData.PageItems.Single().Status);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryReturnsCancelledMatch_IncludesItInCancelledTab()
    {
        var match = CreateMatch(MatchStatus.Cancelled);
        var sport = ModelFactory.CreateSport(166, name: "Tennis");
        match.Event!.Sport = sport;
        match.Event.SportId = sport.Id;
        var participant = ModelFactory.AddParticipant(match, 164, ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(participant);
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = participant.UserId, Tab = MyMatchesTab.Cancelled },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData.PageItems.Single().Id);
        Assert.AreEqual(MatchStatus.Cancelled, result.ResponseData.PageItems.Single().MatchStatus);
    }

    [TestMethod]
    public async Task JoinAsync_WhenRequestHasEmptyUserId_ReturnsValidationFailureWithoutStartingTransaction()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = Guid.NewGuid() });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            It.IsAny<IsolationLevel>(),
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenRequestHasEmptyMatchId_ReturnsValidationFailureWithoutStartingTransaction()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.LeaveAsync(new ParticipationRequestData { UserId = Guid.NewGuid() });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            It.IsAny<IsolationLevel>(),
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>>>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task JoinAsync_WhenMatchIsClosed_ReturnsConflictWithoutAddingParticipant()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch(MatchStatus.Completed);
        matches.Returns(match);
        participants.Returns();
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = match.Id, UserId = Guid.NewGuid() });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        participants.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.MatchParticipant>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task JoinAsync_WhenUserAlreadyJoined_ReturnsConflictWithoutAddingDuplicate()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        var userId = Guid.NewGuid();
        matches.Returns(match);
        participants.Returns(new DataModels.MatchParticipant { MatchId = match.Id, UserId = userId, Status = ParticipantStatus.Joined });
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        participants.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.MatchParticipant>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task JoinAsync_WhenValidUserJoinsOpenMatch_AddsParticipantAndSaves()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        var userId = Guid.NewGuid();
        matches.Returns(match);
        participants.Returns();
        preferences.Returns();
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData
        {
            MatchId = match.Id,
            UserId = userId
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(ParticipantStatus.Joined, result.ResponseData.Status);
        Assert.AreEqual(0, result.ResponseData.WaitlistPosition);
        Assert.IsFalse(result.ResponseData.MatchConfirmed);
        participants.Mock.Verify(x => x.AddAsync(
            It.Is<DataModels.MatchParticipant>(participant => participant.MatchId == match.Id
                && participant.UserId == userId
                && participant.Status == ParticipantStatus.Joined),
            It.IsAny<CancellationToken>()), Times.Once);
        matches.Mock.Verify(x => x.Update(match), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task JoinAsync_WhenMatchIsFull_AddsUserToEndOfWaitlist()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        match.MaxPlayers = 1;
        var existingPlayer = new DataModels.MatchParticipant
        {
            MatchId = match.Id,
            UserId = Guid.NewGuid(),
            Status = ParticipantStatus.Joined
        };
        var userId = Guid.NewGuid();
        matches.Returns(match);
        participants.Returns(existingPlayer);
        preferences.Returns();
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData
        {
            MatchId = match.Id,
            UserId = userId
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(ParticipantStatus.Waitlisted, result.ResponseData.Status);
        Assert.AreEqual(1, result.ResponseData.WaitlistPosition);
        Assert.IsFalse(result.ResponseData.MatchConfirmed);
        participants.Mock.Verify(x => x.AddAsync(
            It.Is<DataModels.MatchParticipant>(participant => participant.MatchId == match.Id
                && participant.UserId == userId
                && participant.Status == ParticipantStatus.Waitlisted),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task JoinAsync_WhenJoinReachesMinimumPlayers_ConfirmsMatchAndNotifiesParticipants()
    {
        var match = CreateMatch();
        var existingPlayer = new DataModels.MatchParticipant
        {
            MatchId = match.Id,
            UserId = Guid.NewGuid(),
            Status = ParticipantStatus.Joined
        };
        var joiningUserId = Guid.NewGuid();
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(existingPlayer);
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        preferences.Returns();
        var notifications = new RepositoryMock<DataModels.Notification>();
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData
        {
            MatchId = match.Id,
            UserId = joiningUserId
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.IsTrue(result.ResponseData.MatchConfirmed);
        Assert.AreEqual(MatchStatus.Confirmed, match.Status);
        notifications.Mock.Verify(x => x.AddRangeAsync(
            It.Is<IEnumerable<DataModels.Notification>>(items => items.Count() == 2
                && items.Any(item => item.UserId == existingPlayer.UserId)
                && items.Any(item => item.UserId == joiningUserId)),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task JoinAsync_WhenUserHasThreeRecentStrikes_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        var userId = Guid.NewGuid();
        matches.Returns(match);
        participants.Returns(
            Strike(Guid.NewGuid(), userId, -3),
            Strike(Guid.NewGuid(), userId, -2),
            Strike(Guid.NewGuid(), userId, -1));
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        participants.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.MatchParticipant>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task JoinAsync_WhenUserSkillIsOutsideMatchRange_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        match.MinSkill = SkillLevel.Intermediate;
        match.MaxSkill = SkillLevel.Advanced;
        var userId = Guid.NewGuid();
        matches.Returns(match);
        participants.Returns();
        preferences.Returns(); // No preference is treated as Beginner.
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        participants.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.MatchParticipant>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenUserIsOrganiser_ReturnsConflictWithoutChangingParticipation()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        matches.Returns(match);
        SetupTransaction<Data.Participation.ResponseModels.LeaveMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = match.OrganiserId });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        participants.Mock.Verify(x => x.Update(It.IsAny<DataModels.MatchParticipant>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenUserIsNotAnActiveParticipant_ReturnsConflict()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        matches.Returns(match);
        participants.Returns();
        SetupTransaction<Data.Participation.ResponseModels.LeaveMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = Guid.NewGuid() });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ParticipationService CreateService(
        RepositoryMock<DataModels.Match> matches,
        RepositoryMock<DataModels.MatchParticipant> participants,
        RepositoryMock<DataModels.SportPreference> preferences,
        RepositoryMock<DataModels.Notification> notifications)
    {
        var timeProvider = new TestTimeProvider(new DateTime(2035, 1, 1, 10, 0, 0));
        return new ParticipationService(matches.Mock.Object, participants.Mock.Object,
            preferences.Mock.Object, notifications.Mock.Object, timeProvider);
    }

    private static DataModels.Match CreateMatch(MatchStatus status = MatchStatus.Open)
    {
        var date = DateOnly.FromDateTime(new DateTime(2035, 1, 2));
        return new DataModels.Match
        {
            Id = Guid.NewGuid(),
            OrganiserId = Guid.NewGuid(),
            Title = "Test match",
            DurationMinutes = 60,
            MinPlayers = 2,
            MaxPlayers = 4,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            Status = status,
            IsDeleted = false,
            RowVersion = [1],
            Event = new DataModels.Event
            {
                SportId = Guid.NewGuid(),
                Venue = new DataModels.Venue { Date = date, StartsAt = new TimeOnly(12, 0), Name = "Test venue", City = "Test city" }
            }
        };
    }

    private static DataModels.MatchParticipant Strike(Guid matchId, Guid userId, int daysAgo)
    {
        return new DataModels.MatchParticipant
        {
            MatchId = matchId,
            UserId = userId,
            Status = ParticipantStatus.NoShow,
            IsLateCancel = false,
            StatusChangedOn = new DateTime(2035, 1, 1, 10, 0, 0).AddDays(daysAgo)
        };
    }

    private static DataModels.MatchParticipant Copy(DataModels.MatchParticipant participant) => new()
    {
        MatchId = participant.MatchId,
        UserId = participant.UserId,
        Status = participant.Status,
        JoinedOn = participant.JoinedOn,
        StatusChangedOn = participant.StatusChangedOn,
        IsLateCancel = participant.IsLateCancel
    };

    private static void SetupTransaction<TResponse>(RepositoryMock<DataModels.Match> matches)
    {
        matches.Mock.Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<ServiceResponse<TResponse>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((IsolationLevel _, Func<CancellationToken, Task<ServiceResponse<TResponse>>> operation, CancellationToken token)
                => operation(token));
    }

    [TestMethod]
    public async Task JoinAsync_WhenUserHasOverlappingBooking_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        var userId = Guid.NewGuid();
        var otherMatch = CreateMatch();
        otherMatch.Id = Guid.NewGuid();
        otherMatch.Event!.Venue.Date = match.Event!.Venue.Date;
        otherMatch.Event.Venue.StartsAt = new TimeOnly(12, 30);
        matches.Returns(match);
        participants.Returns(new DataModels.MatchParticipant
        {
            MatchId = otherMatch.Id,
            UserId = userId,
            Status = ParticipantStatus.Joined,
            Match = otherMatch
        });
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        participants.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.MatchParticipant>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task JoinAsync_WhenPreviousParticipationWasCancelled_ReactivatesExistingRecord()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch();
        var userId = Guid.NewGuid();
        var cancelled = new DataModels.MatchParticipant
        {
            MatchId = match.Id,
            UserId = userId,
            Status = ParticipantStatus.Cancelled,
            JoinedOn = new DateTime(2034, 12, 20),
            StatusChangedOn = new DateTime(2034, 12, 20),
            IsLateCancel = true
        };
        matches.Returns(match);
        participants.Returns(cancelled);
        SetupTransaction<Data.Participation.ResponseModels.JoinMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });

        Assert.AreEqual(ServiceStatus.Success, result.Status);
        Assert.AreEqual(ParticipantStatus.Joined, cancelled.Status);
        Assert.IsFalse(cancelled.IsLateCancel);
        Assert.AreEqual(new DateTime(2035, 1, 1, 10, 0, 0), cancelled.StatusChangedOn);
        participants.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.MatchParticipant>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.Update(match), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }


    [TestMethod]
    public async Task LeaveAsync_WhenJoinedPlayerLeavesAndWaitlistHasEligiblePlayer_PromotesEarliestWaitlistedPlayer()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch(MatchStatus.Confirmed); var leavingId = Guid.NewGuid(); var remainingId = Guid.NewGuid();
        var firstId = Guid.NewGuid(); var secondId = Guid.NewGuid();
        var leaving = new DataModels.MatchParticipant { MatchId = match.Id, UserId = leavingId, Status = ParticipantStatus.Joined };
        var remaining = new DataModels.MatchParticipant { MatchId = match.Id, UserId = remainingId, Status = ParticipantStatus.Joined };
        var first = new DataModels.MatchParticipant { MatchId = match.Id, UserId = firstId, Status = ParticipantStatus.Waitlisted, JoinedOn = new DateTime(2034, 12, 1) };
        var second = new DataModels.MatchParticipant { MatchId = match.Id, UserId = secondId, Status = ParticipantStatus.Waitlisted, JoinedOn = new DateTime(2034, 12, 2) };
        matches.Returns(match); participants.Returns(leaving, remaining, first, second);
        participants.Mock.Setup(x => x.Query(true)).Returns(new[] { Copy(leaving), Copy(remaining), Copy(first), Copy(second) }.BuildMock());
        SetupTransaction<Data.Participation.ResponseModels.LeaveMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);
        var result = await service.LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = leavingId });
        Assert.IsTrue(result.IsSuccess); Assert.IsTrue(result.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Cancelled, leaving.Status); Assert.AreEqual(ParticipantStatus.Joined, first.Status);
        Assert.AreEqual(ParticipantStatus.Waitlisted, second.Status);
        Assert.AreEqual(new DateTime(2035, 1, 1, 10, 0, 0), first.StatusChangedOn);
        notifications.Mock.Verify(x => x.AddRangeAsync(It.Is<IEnumerable<DataModels.Notification>>(items => items.Any(n => n.UserId == firstId && n.Type == NotificationType.Promoted)), It.IsAny<CancellationToken>()), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenEarliestWaitlistedPlayerIsBlockedByStrikes_SkipsThemAndPromotesNextEligiblePlayer()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch(MatchStatus.Confirmed); var leavingId = Guid.NewGuid(); var blockedId = Guid.NewGuid(); var eligibleId = Guid.NewGuid();
        var leaving = new DataModels.MatchParticipant { MatchId = match.Id, UserId = leavingId, Status = ParticipantStatus.Joined };
        var blocked = new DataModels.MatchParticipant { MatchId = match.Id, UserId = blockedId, Status = ParticipantStatus.Waitlisted, JoinedOn = new DateTime(2034, 12, 1) };
        var eligible = new DataModels.MatchParticipant { MatchId = match.Id, UserId = eligibleId, Status = ParticipantStatus.Waitlisted, JoinedOn = new DateTime(2034, 12, 2) };
        var strike1 = Strike(Guid.NewGuid(), blockedId, -3); var strike2 = Strike(Guid.NewGuid(), blockedId, -2); var strike3 = Strike(Guid.NewGuid(), blockedId, -1);
        matches.Returns(match); participants.Returns(leaving, blocked, eligible, strike1, strike2, strike3);
        participants.Mock.Setup(x => x.Query(true)).Returns(new[] { Copy(leaving), Copy(blocked), Copy(eligible), Copy(strike1), Copy(strike2), Copy(strike3) }.BuildMock());
        SetupTransaction<Data.Participation.ResponseModels.LeaveMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);
        var result = await service.LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = leavingId });
        Assert.IsTrue(result.IsSuccess); Assert.IsTrue(result.ResponseData.PromotedAnotherPlayer);
        Assert.AreEqual(ParticipantStatus.Waitlisted, blocked.Status); Assert.AreEqual(ParticipantStatus.Joined, eligible.Status);
        notifications.Mock.Verify(x => x.AddRangeAsync(It.Is<IEnumerable<DataModels.Notification>>(items => items.Any(n => n.UserId == eligibleId && n.Type == NotificationType.Promoted)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenJoinedPlayerCancelsWithinLateCancelWindow_AddsStrikeAndReopensMatchBelowMinimum()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch(MatchStatus.Confirmed); match.MinPlayers = 2;
        match.Event!.Venue.Date = new DateOnly(2035, 1, 1); match.Event.Venue.StartsAt = new TimeOnly(11, 0);
        var userId = Guid.NewGuid(); var participant = new DataModels.MatchParticipant { MatchId = match.Id, UserId = userId, Status = ParticipantStatus.Joined };
        matches.Returns(match); participants.Returns(participant);
        participants.Mock.Setup(x => x.Query(true)).Returns(new[] { Copy(participant) }.BuildMock());
        SetupTransaction<Data.Participation.ResponseModels.LeaveMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);
        var result = await service.LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });
        Assert.IsTrue(result.IsSuccess); Assert.IsTrue(result.ResponseData.IsLateCancel); Assert.IsFalse(result.ResponseData.PromotedAnotherPlayer);
        Assert.IsTrue(participant.IsLateCancel); Assert.AreEqual(ParticipantStatus.Cancelled, participant.Status);
        Assert.AreEqual(MatchStatus.Open, match.Status);
        notifications.Mock.Verify(x => x.AddRangeAsync(It.Is<IEnumerable<DataModels.Notification>>(items => items.Any(n => n.UserId == userId && n.Type == NotificationType.StrikeAdded)), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task LeaveAsync_WhenWaitlistedPlayerLeaves_DoesNotAddStrikeOrPromoteAnotherPlayer()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var match = CreateMatch(MatchStatus.Confirmed); var userId = Guid.NewGuid();
        var waiting = new DataModels.MatchParticipant { MatchId = match.Id, UserId = userId, Status = ParticipantStatus.Waitlisted };
        var next = new DataModels.MatchParticipant { MatchId = match.Id, UserId = Guid.NewGuid(), Status = ParticipantStatus.Waitlisted, JoinedOn = new DateTime(2034, 12, 2) };
        matches.Returns(match); participants.Returns(waiting, next);
        participants.Mock.Setup(x => x.Query(true)).Returns(new[] { Copy(waiting), Copy(next) }.BuildMock());
        SetupTransaction<Data.Participation.ResponseModels.LeaveMatchResponseModel>(matches);
        var service = CreateService(matches, participants, preferences, notifications);
        var result = await service.LeaveAsync(new ParticipationRequestData { MatchId = match.Id, UserId = userId });
        Assert.IsTrue(result.IsSuccess); Assert.IsFalse(result.ResponseData.IsLateCancel); Assert.IsFalse(result.ResponseData.PromotedAnotherPlayer);
        Assert.IsFalse(waiting.IsLateCancel); Assert.AreEqual(ParticipantStatus.Cancelled, waiting.Status);
        Assert.AreEqual(ParticipantStatus.Waitlisted, next.Status);
        notifications.Mock.Verify(x => x.AddRangeAsync(It.IsAny<IEnumerable<DataModels.Notification>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task JoinAsync_WhenEveryAttemptHasConcurrencyConflict_ReturnsConflictAndClearsTrackerForEachAttempt()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        matches.Mock
            .Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((IsolationLevel _, Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>> _, CancellationToken _)
                => Task.FromException<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>(new DbUpdateConcurrencyException()));
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.JoinAsync(new ParticipationRequestData
        {
            MatchId = Guid.NewGuid(),
            UserId = Guid.NewGuid()
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            IsolationLevel.Serializable,
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.JoinMatchResponseModel>>>>(),
            It.IsAny<CancellationToken>()), Times.Exactly(6));
        matches.Mock.Verify(x => x.ClearChangeTracker(), Times.Exactly(6));
    }

    [TestMethod]
    public async Task LeaveAsync_WhenEveryAttemptHasConcurrencyConflict_ReturnsConflictAndClearsTrackerForEachAttempt()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var preferences = new RepositoryMock<DataModels.SportPreference>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        matches.Mock
            .Setup(x => x.ExecuteInTransactionAsync(
                It.IsAny<IsolationLevel>(),
                It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>>>(),
                It.IsAny<CancellationToken>()))
            .Returns((IsolationLevel _, Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>> _, CancellationToken _)
                => Task.FromException<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>(new DbUpdateConcurrencyException()));
        var service = CreateService(matches, participants, preferences, notifications);

        var result = await service.LeaveAsync(new ParticipationRequestData
        {
            MatchId = Guid.NewGuid(),
            UserId = Guid.NewGuid()
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        matches.Mock.Verify(x => x.ExecuteInTransactionAsync(
            IsolationLevel.Serializable,
            It.IsAny<Func<CancellationToken, Task<ServiceResponse<Data.Participation.ResponseModels.LeaveMatchResponseModel>>>>(),
            It.IsAny<CancellationToken>()), Times.Exactly(6));
        matches.Mock.Verify(x => x.ClearChangeTracker(), Times.Exactly(6));
    }
}
