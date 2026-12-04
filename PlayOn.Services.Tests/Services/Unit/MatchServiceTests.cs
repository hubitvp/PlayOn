using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Match.RequestData;
using PlayOn.Services.Data.Match.ResponseModels;
using PlayOn.Services.Tests.Substitutes;
using System.Data;
using DataModels = PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class MatchServiceTests
{
    [TestMethod]
    public async Task GetSportOptionsAsync_WhenRepositoryIsEmpty_ReturnsEmptyOptions()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object,
            courts.Mock.Object, venues.Mock.Object, participants.Mock.Object,
            notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetSportOptionsAsync();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.Count);
        sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task GetVenueOptionsAsync_WhenRepositoryIsEmpty_ReturnsEmptyOptions()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetVenueOptionsAsync(null);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.Count);
    }

    [TestMethod]
    public async Task GetCourtOptionsAsync_WhenRepositoryIsEmpty_ReturnsEmptyOptions()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetCourtOptionsAsync();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.Count);
    }

    [TestMethod]
    public async Task GetOptionsAsync_WhenRepositoriesAreEmpty_ReturnsSuccessfulEmptyOptions()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetOptionsAsync(null);

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public async Task GetOptionsAsync_WhenRepositoriesReturnRows_MapsSportCourtAndAvailableVenueOptions()
    {
        var sport = ModelFactory.CreateSport(101, name: "Basketball");
        var court = ModelFactory.CreateCourt(102, name: "Court One");
        court.Sports.Add(new DataModels.CourtSport
        {
            CourtId = court.Id,
            Court = court,
            SportId = sport.Id,
            Sport = sport
        });
        var venue = ModelFactory.CreateVenue(103, name: "Available Hall");
        var sports = new RepositoryMock<DataModels.Sport>();
        sports.Returns(sport);
        var courts = new RepositoryMock<DataModels.Court>();
        courts.Returns(court);
        var venues = new RepositoryMock<DataModels.Venue>();
        venues.Returns(venue);
        var matches = new RepositoryMock<DataModels.Match>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetOptionsAsync(ModelFactory.SampleDate);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(sport.Id, result.ResponseData.SportOptions.Single().Id);
        CollectionAssert.AreEqual(new[] { sport.Id }, result.ResponseData.CourtOptions.Single().SportIds.ToArray());
        Assert.AreEqual(venue.Id, result.ResponseData.VenueOptions.Single().Id);
    }

    [TestMethod]
    public async Task GetOptionsAsync_WhenSportOptionsFail_ReturnsFailureWithoutRequestingCourtsOrVenues()
    {
        var service = CreatePartialMatchService();
        var failure = ServiceResponse<IReadOnlyList<SportOptionResponseModel>>.Failure("Sport options failed.");
        service.Setup(x => x.GetSportOptionsAsync()).ReturnsAsync(failure);

        var result = await service.Object.GetOptionsAsync(null);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Sport options failed.", result.Errors.Single().ErrorMessage);
        service.Verify(x => x.GetCourtOptionsAsync(), Times.Never);
        service.Verify(x => x.GetVenueOptionsAsync(It.IsAny<DateOnly?>()), Times.Never);
    }

    [TestMethod]
    public async Task GetOptionsAsync_WhenCourtOptionsFail_ReturnsFailureWithoutRequestingVenues()
    {
        var service = CreatePartialMatchService();
        service.Setup(x => x.GetSportOptionsAsync())
            .ReturnsAsync(ServiceResponse<IReadOnlyList<SportOptionResponseModel>>.Success([]));
        var failure = ServiceResponse<IReadOnlyList<CourtOptionResponseModel>>.Failure("Court options failed.");
        service.Setup(x => x.GetCourtOptionsAsync()).ReturnsAsync(failure);

        var result = await service.Object.GetOptionsAsync(null);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Court options failed.", result.Errors.Single().ErrorMessage);
        service.Verify(x => x.GetSportOptionsAsync(), Times.Once);
        service.Verify(x => x.GetVenueOptionsAsync(It.IsAny<DateOnly?>()), Times.Never);
    }

    [TestMethod]
    public async Task GetOptionsAsync_WhenVenueOptionsFail_ReturnsFailure()
    {
        var service = CreatePartialMatchService();
        service.Setup(x => x.GetSportOptionsAsync())
            .ReturnsAsync(ServiceResponse<IReadOnlyList<SportOptionResponseModel>>.Success([]));
        service.Setup(x => x.GetCourtOptionsAsync())
            .ReturnsAsync(ServiceResponse<IReadOnlyList<CourtOptionResponseModel>>.Success([]));
        var failure = ServiceResponse<IReadOnlyList<VenueOptionResponseModel>>.Failure("Venue options failed.");
        service.Setup(x => x.GetVenueOptionsAsync(It.IsAny<DateOnly?>())).ReturnsAsync(failure);

        var result = await service.Object.GetOptionsAsync(null);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Venue options failed.", result.Errors.Single().ErrorMessage);
        service.Verify(x => x.GetSportOptionsAsync(), Times.Once);
        service.Verify(x => x.GetCourtOptionsAsync(), Times.Once);
        service.Verify(x => x.GetVenueOptionsAsync(It.IsAny<DateOnly?>()), Times.Once);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoriesAreEmpty_ReturnsSuccessfulEmptyPage()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetSinglePageAsync(new MatchSearchRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutQueryingMatches()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.GetSinglePageAsync(
            new MatchSearchRequestData { SearchTerm = new string('x', 61) },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenSortedByMostSpots_ReturnsMatchesWithMostFreeSpotsFirst()
    {
        var nearlyFull = ModelFactory.CreateMatch(125);
        nearlyFull.MaxPlayers = 4;
        ModelFactory.AddParticipant(nearlyFull, 126, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(nearlyFull, 127, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(nearlyFull, 128, ParticipantStatus.Joined);

        var halfFull = ModelFactory.CreateMatch(129);
        halfFull.MaxPlayers = 6;
        ModelFactory.AddParticipant(halfFull, 130, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(halfFull, 131, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(halfFull, 132, ParticipantStatus.Joined);

        var empty = ModelFactory.CreateMatch(133);
        empty.MaxPlayers = 6;
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(nearlyFull, halfFull, empty);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.GetSinglePageAsync(
            new MatchSearchRequestData { Sort = MatchSort.MostSpots },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        CollectionAssert.AreEqual(
            new[] { empty.Id, halfFull.Id, nearlyFull.Id },
            result.ResponseData.PageItems.Select(x => x.Id).ToArray());
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRepositoriesAreEmpty_ReturnsSuccessfulResponse()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetMainResponseModelAsync(new MatchSearchRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRepositoriesReturnMatchForValidFilters_ReturnsMatchAndOptions()
    {
        var sport = ModelFactory.CreateSport(131, name: "Basketball");
        var match = ModelFactory.CreateMatch(132);
        match.Event!.Sport = sport;
        match.Event.SportId = sport.Id;
        match.Event.Venue.City = "Plovdiv";

        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        sports.Returns(sport);
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetMainResponseModelAsync(
            new MatchSearchRequestData
            {
                SearchTerm = "Saturday",
                SportId = sport.Id,
                City = "Plovdiv",
                From = ModelFactory.SampleDate,
                Skill = SkillLevel.Beginner,
                OnlyWithFreeSpots = true,
                Sort = MatchSort.Cheapest
            },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        var card = result.ResponseData.Page.PageItems.Single();
        Assert.AreEqual(match.Id, card.Id);
        Assert.AreEqual(match.Title, card.Title);
        Assert.AreEqual(0, card.Joined);
        Assert.AreEqual(sport.Id, result.ResponseData.Options.SportOptions.Single().Id);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRequestIsInvalid_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetMainResponseModelAsync(
            new MatchSearchRequestData { SearchTerm = new string('x', 61) }, new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenOptionsFail_ReturnsOptionsFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new Mock<MatchService>(matches.Mock.Object, sports.Mock.Object,
            courts.Mock.Object, venues.Mock.Object, participants.Mock.Object,
            notifications.Mock.Object, TimeProvider.System)
        {
            CallBase = true
        };
        var failure = ServiceResponse<MatchOptionsResponseModel>.Failure("Options unavailable.");
        service.Setup(x => x.GetOptionsAsync(It.IsAny<DateOnly?>())).ReturnsAsync(failure);

        var result = await service.Object.GetMainResponseModelAsync(
            new MatchSearchRequestData(), new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Options unavailable.", result.Errors.Single().ErrorMessage);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
        service.Verify(x => x.GetOptionsAsync(It.IsAny<DateOnly?>()), Times.Once);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenSportDoesNotExist_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetMainResponseModelAsync(
            new MatchSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
    }

    [TestMethod]
    public async Task GetDetailsAsync_WhenRepositoryReturnsMatchAndJoinedViewer_MapsDetailsAndActions()
    {
        var match = ModelFactory.CreateMatch(133, MatchStatus.Open);
        var participant = ModelFactory.AddParticipant(match, 134, ParticipantStatus.Joined);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetDetailsAsync(match.Id, participant.UserId, isAdmin: false);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData.Id);
        Assert.AreEqual(ParticipantStatus.Joined, result.ResponseData.CurrentUserStatus);
        Assert.IsTrue(result.ResponseData.CanLeave);
        Assert.AreEqual(1, result.ResponseData.Joined);
        Assert.AreEqual(participant.User.DisplayName, result.ResponseData.Participants.Single().DisplayName);
    }

    [TestMethod]
    public async Task GetDetailsAsync_WhenOrganiserRequestsDetails_EnablesManagementActions()
    {
        var match = ModelFactory.CreateMatch(169, MatchStatus.Open);
        var participant = ModelFactory.AddParticipant(match, 170, ParticipantStatus.Joined);
        participant.UserId = match.OrganiserId;
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object,
            courts.Mock.Object, venues.Mock.Object, participants.Mock.Object,
            notifications.Mock.Object, new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetDetailsAsync(match.Id, match.OrganiserId, isAdmin: false);

        Assert.IsTrue(result.IsSuccess);
        Assert.IsTrue(result.ResponseData.CanManage);
        Assert.IsFalse(result.ResponseData.CanLeave);
        Assert.IsTrue(result.ResponseData.Participants.Single().IsOrganiser);
    }

    [TestMethod]
    public async Task GetDetailsAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetDetailsAsync(Guid.NewGuid(), null, false);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task GetForEditAndDisplayDataAsync_WhenRepositoryReturnsMatchForOrganiser_ReturnsEditModels()
    {
        var match = ModelFactory.CreateMatch(135, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var edit = await service.GetForEditAsync(match.Id, match.OrganiserId, userIsAdmin: false);
        var display = await service.GetEditDisplayDataAsync(match.Id, match.OrganiserId, userIsAdmin: false);

        Assert.IsTrue(edit.IsSuccess);
        Assert.AreEqual(match.Title, edit.ResponseData.Title);
        Assert.AreEqual(match.Event!.Sport.Name, display.ResponseData.SportName);
        Assert.AreEqual(0, display.ResponseData.JoinedCount);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetForEditAsync(Guid.NewGuid(), Guid.NewGuid(), false);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task GetEditDisplayDataAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetEditDisplayDataAsync(Guid.NewGuid(), Guid.NewGuid(), false);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task GetForCancelAsync_WhenRepositoryReturnsOpenMatchForOrganiser_ReturnsSummary()
    {
        var match = ModelFactory.CreateMatch(148, MatchStatus.Open);
        ModelFactory.AddParticipant(match, 149, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 150, ParticipantStatus.Waitlisted);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetForCancelAsync(match.Id, match.OrganiserId, userIsAdmin: false);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Title, result.ResponseData.Title);
        Assert.AreEqual(1, result.ResponseData.JoinedCount);
        Assert.AreEqual(match.Event!.Venue.Name, result.ResponseData.VenueName);
    }

    [TestMethod]
    public async Task GetForCancelAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.GetForCancelAsync(Guid.NewGuid(), Guid.NewGuid(), false);

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }


    [TestMethod]
    public async Task CreateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutAddingMatch()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.CreateAsync(new MatchCreateRequestData { Title = string.Empty });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.Match>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutSaving()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.UpdateAsync(new MatchUpdateRequestData { Title = string.Empty });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CancelAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutSaving()
    {
        var matches = new RepositoryMock<DataModels.Match>(); var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>(); var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>(); var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.CancelAsync(new MatchCancelRequestData { Reason = string.Empty });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    [DataRow("duration-step")]
    [DataRow("players-order")]
    [DataRow("skill-order")]
    [DataRow("negative-price")]
    [DataRow("trimmed-title")]
    public async Task CreateAsync_WhenBusinessValidationRuleIsViolated_ReturnsInvalidInput(string scenario)
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var request = new MatchCreateRequestData
        {
            Title = "Valid match",
            DurationMinutes = 60,
            MinPlayers = 2,
            MaxPlayers = 4,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 10,
            OrganiserId = Guid.NewGuid(),
            SportId = Guid.NewGuid(),
            CourtId = Guid.NewGuid(),
            VenueId = Guid.NewGuid()
        };

        switch (scenario)
        {
            case "duration-step": request.DurationMinutes = 61; break;
            case "players-order": request.MinPlayers = 5; request.MaxPlayers = 4; break;
            case "skill-order": request.MinSkill = SkillLevel.Advanced; request.MaxSkill = SkillLevel.Beginner; break;
            case "negative-price": request.PricePerPlayer = -1; break;
            case "trimmed-title": request.Title = "   a   "; break;
        }

        var result = await service.CreateAsync(request);

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, scenario);
        matches.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.Match>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenDurationIsOutsideAllowedRange_ReturnsInvalidInputBeforeQuerying()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object, TimeProvider.System);

        var result = await service.UpdateAsync(new MatchUpdateRequestData
        {
            MatchId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            RowVersion = [1],
            Title = "Valid match",
            DurationMinutes = 1,
            MinPlayers = 2,
            MaxPlayers = 4,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 10
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAsync_WhenRepositoriesReturnValidSportCourtAndSlot_CreatesMatch()
    {
        var sport = ModelFactory.CreateSport(141);
        var court = ModelFactory.CreateCourt(142);
        court.Sports.Add(new DataModels.CourtSport
        {
            CourtId = court.Id,
            Court = court,
            SportId = sport.Id,
            Sport = sport
        });
        var venue = ModelFactory.CreateVenue(143);
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        sports.Returns(sport);
        var courts = new RepositoryMock<DataModels.Court>();
        courts.Returns(court);
        var venues = new RepositoryMock<DataModels.Venue>();
        venues.Returns(venue);
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.CreateAsync(new MatchCreateRequestData
        {
            Title = "Weekend basketball",
            Description = "Friendly game",
            DurationMinutes = 90,
            MinPlayers = 2,
            MaxPlayers = 4,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 10,
            OrganiserId = ModelFactory.Id(144),
            SportId = sport.Id,
            CourtId = court.Id,
            VenueId = venue.Id
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreNotEqual(Guid.Empty, result.ResponseData);
        matches.Mock.Verify(x => x.AddAsync(
            It.Is<DataModels.Match>(created => created.Id == result.ResponseData
                && created.Event!.SportId == sport.Id
                && created.Event.VenueId == venue.Id),
            It.IsAny<CancellationToken>()), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenRepositoryReturnsEditableMatch_UpdatesAndSavesMatch()
    {
        var match = ModelFactory.CreateMatch(145, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.UpdateAsync(new MatchUpdateRequestData
        {
            MatchId = match.Id,
            UserId = match.OrganiserId,
            UserIsAdmin = false,
            RowVersion = match.RowVersion,
            Title = "Updated match title",
            Description = "Updated description",
            DurationMinutes = 90,
            MinPlayers = 2,
            MaxPlayers = 4,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 12
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("Updated match title", match.Title);
        Assert.AreEqual(12, match.PricePerPlayer);
        matches.Mock.Verify(x => x.SetOriginalPropertyValue(
            match, It.IsAny<System.Linq.Expressions.Expression<Func<DataModels.Match, byte[]>>>(), match.RowVersion), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task CancelAsync_WhenRepositoryReturnsEditableMatch_CancelsAndNotifiesParticipants()
    {
        var match = ModelFactory.CreateMatch(151, MatchStatus.Confirmed);
        var joined = ModelFactory.AddParticipant(match, 152, ParticipantStatus.Joined);
        var waitlisted = ModelFactory.AddParticipant(match, 153, ParticipantStatus.Waitlisted);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        participants.Returns(joined, waitlisted);
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.CancelAsync(new MatchCancelRequestData
        {
            MatchId = match.Id,
            UserId = match.OrganiserId,
            UserIsAdmin = false,
            Reason = "  Weather conditions  "
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(match.Id, result.ResponseData);
        Assert.AreEqual(MatchStatus.Cancelled, match.Status);
        Assert.AreEqual("Weather conditions", match.CancelReason);
        notifications.Mock.Verify(x => x.AddRangeAsync(
            It.Is<IEnumerable<DataModels.Notification>>(items => items.Count() == 2
                && items.Any(item => item.UserId == joined.UserId)
                && items.Any(item => item.UserId == waitlisted.UserId)),
            It.IsAny<CancellationToken>()), Times.Once);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenSportDoesNotExist_ReturnsValidationFailureWithoutQueryingMatches()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var courts = new RepositoryMock<DataModels.Court>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateMatchService(matches, sports, courts, venues, participants, notifications);

        var result = await service.GetSinglePageAsync(
            new MatchSearchRequestData { SportId = ModelFactory.Id(160) },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenActorIsNotOrganiserOrAdmin_ReturnsForbidden()
    {
        var match = ModelFactory.CreateMatch(161, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.GetForEditAsync(match.Id, ModelFactory.Id(162), userIsAdmin: false);

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
    }

    [TestMethod]
    public async Task GetForEditAsync_WhenMatchIsTooCloseToEdit_ReturnsTimeLocked()
    {
        var match = ModelFactory.CreateMatch(163, MatchStatus.Open);
        match.Event!.Venue.Date = DateOnly.FromDateTime(ModelFactory.SampleNow).AddDays(1);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.GetForEditAsync(match.Id, match.OrganiserId, userIsAdmin: false);

        Assert.AreEqual(ServiceStatus.TimeLocked, result.Status);
        Assert.AreEqual(match.Title, result.ResponseData.Title);
    }

    [TestMethod]
    public async Task GetEditDisplayDataAsync_WhenActorIsNotOrganiserOrAdmin_ReturnsForbidden()
    {
        var match = ModelFactory.CreateMatch(164, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.GetEditDisplayDataAsync(match.Id, ModelFactory.Id(165), userIsAdmin: false);

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.UpdateAsync(CreateUpdateRequest(ModelFactory.Id(166), ModelFactory.Id(167)));

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenActorIsNotOrganiserOrAdmin_ReturnsForbidden()
    {
        var match = ModelFactory.CreateMatch(168, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.UpdateAsync(CreateUpdateRequest(match.Id, ModelFactory.Id(169)));

        Assert.AreEqual(ServiceStatus.Forbidden, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenMatchIsTimeLocked_ReturnsTimeLockedWithoutSaving()
    {
        var match = ModelFactory.CreateMatch(179, MatchStatus.Open);
        match.Event!.Venue.Date = DateOnly.FromDateTime(ModelFactory.SampleNow).AddDays(1);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.UpdateAsync(CreateUpdateRequest(match.Id, match.OrganiserId));

        Assert.AreEqual(ServiceStatus.TimeLocked, result.Status);
        Assert.AreEqual(match.Id, result.ResponseData);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenMaximumPlayersIsBelowJoinedCount_ReturnsValidationFailure()
    {
        var match = ModelFactory.CreateMatch(170, MatchStatus.Open);
        for (var i = 0; i < 6; i++)
        {
            ModelFactory.AddParticipant(match, 171 + i, ParticipantStatus.Joined);
        }
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.UpdateAsync(CreateUpdateRequest(match.Id, match.OrganiserId, maxPlayers: 5));

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenMaximumPlayersExceedsCourtCapacity_ReturnsValidationFailure()
    {
        var match = ModelFactory.CreateMatch(177, MatchStatus.Open);
        match.Event!.Court.Capacity = 4;
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.UpdateAsync(CreateUpdateRequest(match.Id, match.OrganiserId, maxPlayers: 5));

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenSaveDetectsConcurrencyConflict_ReturnsConflict()
    {
        var match = ModelFactory.CreateMatch(178, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        matches.Mock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException());
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.UpdateAsync(CreateUpdateRequest(match.Id, match.OrganiserId));

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
    }

    [TestMethod]
    [DataRow("sport-missing")]
    [DataRow("court-missing")]
    [DataRow("unsupported-sport")]
    [DataRow("court-capacity")]
    [DataRow("slot-missing")]
    [DataRow("slot-deleted")]
    [DataRow("slot-taken")]
    public async Task CreateAsync_WhenRepositoryReferencesAreInvalid_ReturnsValidationFailure(string scenario)
    {
        var sport = ModelFactory.CreateSport(180);
        var court = ModelFactory.CreateCourt(181);
        if (scenario is not "unsupported-sport")
        {
            court.Sports.Add(new DataModels.CourtSport
            {
                CourtId = court.Id,
                Court = court,
                SportId = sport.Id,
                Sport = sport
            });
        }
        if (scenario == "court-capacity")
        {
            court.Capacity = 2;
        }
        var venue = scenario == "slot-taken"
            ? ModelFactory.CreateMatch(182).Event!.Venue
            : ModelFactory.CreateVenue(183);
        venue.IsDeleted = scenario == "slot-deleted";
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        if (scenario != "sport-missing")
        {
            sports.Returns(sport);
        }
        var courts = new RepositoryMock<DataModels.Court>();
        if (scenario is not "court-missing")
        {
            courts.Returns(court);
        }
        var venues = new RepositoryMock<DataModels.Venue>();
        if (scenario is not "slot-missing")
        {
            venues.Returns(venue);
        }
        var service = CreateMatchService(matches, sports, courts, venues,
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.CreateAsync(CreateCreateRequest(sport.Id, court.Id, venue.Id));

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status, scenario);
        matches.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.Match>(), It.IsAny<CancellationToken>()), Times.Never);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAsync_WhenSlotFallsInsideBookingLock_ReturnsValidationFailure()
    {
        var sport = ModelFactory.CreateSport(184);
        var court = ModelFactory.CreateCourt(185);
        court.Sports.Add(new DataModels.CourtSport
        {
            CourtId = court.Id,
            Court = court,
            SportId = sport.Id,
            Sport = sport
        });
        var venue = ModelFactory.CreateVenue(186);
        venue.Date = DateOnly.FromDateTime(ModelFactory.SampleNow).AddDays(1);
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        sports.Returns(sport);
        var courts = new RepositoryMock<DataModels.Court>();
        courts.Returns(court);
        var venues = new RepositoryMock<DataModels.Venue>();
        venues.Returns(venue);
        var service = CreateMatchService(matches, sports, courts, venues,
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.CreateAsync(CreateCreateRequest(sport.Id, court.Id, venue.Id));

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.Match>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task CreateAsync_WhenSaveFailsBecauseSlotWasTaken_ReturnsConflict()
    {
        var sport = ModelFactory.CreateSport(187);
        var court = ModelFactory.CreateCourt(188);
        court.Sports.Add(new DataModels.CourtSport
        {
            CourtId = court.Id,
            Court = court,
            SportId = sport.Id,
            Sport = sport
        });
        var venue = ModelFactory.CreateVenue(189);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Mock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Microsoft.EntityFrameworkCore.DbUpdateException());
        var sports = new RepositoryMock<DataModels.Sport>();
        sports.Returns(sport);
        var courts = new RepositoryMock<DataModels.Court>();
        courts.Returns(court);
        var venues = new RepositoryMock<DataModels.Venue>();
        venues.Returns(venue);
        var service = CreateMatchService(matches, sports, courts, venues,
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.CreateAsync(CreateCreateRequest(sport.Id, court.Id, venue.Id));

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        matches.Mock.Verify(x => x.AddAsync(It.IsAny<DataModels.Match>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow("forbidden", ServiceStatus.Forbidden)]
    [DataRow("not-open", ServiceStatus.Forbidden)]
    [DataRow("time-locked", ServiceStatus.TimeLocked)]
    public async Task GetForCancelAsync_WhenUserCannotCancelMatch_ReturnsExpectedFailure(string scenario, ServiceStatus expectedStatus)
    {
        var status = scenario == "not-open" ? MatchStatus.Completed : MatchStatus.Open;
        var match = ModelFactory.CreateMatch(190, status);
        if (scenario == "time-locked")
        {
            match.Event!.Venue.Date = DateOnly.FromDateTime(ModelFactory.SampleNow).AddDays(1);
        }
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());
        var actorId = scenario == "forbidden" ? ModelFactory.Id(191) : match.OrganiserId;

        var result = await service.GetForCancelAsync(match.Id, actorId, userIsAdmin: false);

        Assert.AreEqual(expectedStatus, result.Status, scenario);
    }

    [TestMethod]
    public async Task GetForCancelAsync_WhenTimeLocked_ReturnsJoinedParticipantCount()
    {
        var match = ModelFactory.CreateMatch(197, MatchStatus.Open);
        match.Event!.Venue.Date = DateOnly.FromDateTime(ModelFactory.SampleNow).AddDays(1);
        ModelFactory.AddParticipant(match, 198, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 199, ParticipantStatus.Waitlisted);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.GetForCancelAsync(match.Id, match.OrganiserId, userIsAdmin: false);

        Assert.AreEqual(ServiceStatus.TimeLocked, result.Status);
        Assert.AreEqual(1, result.ResponseData.JoinedCount);
    }

    [TestMethod]
    public async Task CancelAsync_WhenMatchDoesNotExist_ReturnsNotFound()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());

        var result = await service.CancelAsync(new MatchCancelRequestData
        {
            MatchId = ModelFactory.Id(192),
            UserId = ModelFactory.Id(193),
            Reason = "Weather"
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
    }

    [TestMethod]
    public async Task CancelAsync_WhenSaveDetectsConcurrencyConflict_ReturnsConflict()
    {
        var match = ModelFactory.CreateMatch(198, MatchStatus.Open);
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        matches.Mock.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException());
        var participants = new RepositoryMock<DataModels.MatchParticipant>();
        var notifications = new RepositoryMock<DataModels.Notification>();
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            participants,
            notifications);

        var result = await service.CancelAsync(new MatchCancelRequestData
        {
            MatchId = match.Id,
            UserId = match.OrganiserId,
            Reason = "Weather"
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    [DataRow("forbidden", ServiceStatus.Forbidden)]
    [DataRow("time-locked", ServiceStatus.TimeLocked)]
    [DataRow("not-open", ServiceStatus.Conflict)]
    public async Task CancelAsync_WhenMatchCannotBeCancelled_ReturnsExpectedFailure(string scenario, ServiceStatus expectedStatus)
    {
        var status = scenario == "not-open" ? MatchStatus.Completed : MatchStatus.Open;
        var match = ModelFactory.CreateMatch(194, status);
        if (scenario == "time-locked")
        {
            match.Event!.Venue.Date = DateOnly.FromDateTime(ModelFactory.SampleNow).AddDays(1);
        }
        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var service = CreateMatchService(matches,
            new RepositoryMock<DataModels.Sport>(),
            new RepositoryMock<DataModels.Court>(),
            new RepositoryMock<DataModels.Venue>(),
            new RepositoryMock<DataModels.MatchParticipant>(),
            new RepositoryMock<DataModels.Notification>());
        var actorId = scenario == "forbidden" ? ModelFactory.Id(195) : match.OrganiserId;

        var result = await service.CancelAsync(new MatchCancelRequestData
        {
            MatchId = match.Id,
            UserId = actorId,
            Reason = "Weather"
        });

        Assert.AreEqual(expectedStatus, result.Status, scenario);
        matches.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static MatchService CreateMatchService(
        RepositoryMock<DataModels.Match> matches,
        RepositoryMock<DataModels.Sport> sports,
        RepositoryMock<DataModels.Court> courts,
        RepositoryMock<DataModels.Venue> venues,
        RepositoryMock<DataModels.MatchParticipant> participants,
        RepositoryMock<DataModels.Notification> notifications)
    {
        return new MatchService(matches.Mock.Object, sports.Mock.Object, courts.Mock.Object,
            venues.Mock.Object, participants.Mock.Object, notifications.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));
    }

    private static Mock<MatchService> CreatePartialMatchService()
    {
        return new Mock<MatchService>(
            Mock.Of<PlayOn.Data.RepositoryContract.IRepository<DataModels.Match>>(),
            Mock.Of<PlayOn.Data.RepositoryContract.IRepository<DataModels.Sport>>(),
            Mock.Of<PlayOn.Data.RepositoryContract.IRepository<DataModels.Court>>(),
            Mock.Of<PlayOn.Data.RepositoryContract.IRepository<DataModels.Venue>>(),
            Mock.Of<PlayOn.Data.RepositoryContract.IRepository<DataModels.MatchParticipant>>(),
            Mock.Of<PlayOn.Data.RepositoryContract.IRepository<DataModels.Notification>>(),
            new TestTimeProvider(ModelFactory.SampleNow))
        {
            CallBase = true
        };
    }

    private static MatchUpdateRequestData CreateUpdateRequest(
        Guid matchId,
        Guid userId,
        int maxPlayers = 22)
    {
        return new MatchUpdateRequestData
        {
            MatchId = matchId,
            UserId = userId,
            RowVersion = [1],
            Title = "Updated match title",
            Description = "Updated description",
            DurationMinutes = 90,
            MinPlayers = 2,
            MaxPlayers = maxPlayers,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 12
        };
    }

    private static MatchCreateRequestData CreateCreateRequest(Guid sportId, Guid courtId, Guid venueId)
    {
        return new MatchCreateRequestData
        {
            Title = "Weekend basketball",
            Description = "Friendly game",
            DurationMinutes = 90,
            MinPlayers = 2,
            MaxPlayers = 4,
            MinSkill = SkillLevel.Beginner,
            MaxSkill = SkillLevel.Advanced,
            PricePerPlayer = 10,
            OrganiserId = ModelFactory.Id(196),
            SportId = sportId,
            CourtId = courtId,
            VenueId = venueId
        };
    }
}
