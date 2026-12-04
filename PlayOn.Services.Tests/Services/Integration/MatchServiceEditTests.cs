using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Match.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for MatchServiceEditTests.</summary>
[TestClass]
public sealed class MatchServiceEditTests : PlayOnServiceTest
{
    private readonly ApplicationUser Organiser = TestData.NewUser("Organiser");

    private static async Task<(PlayOnDbContext DbContext, IMatchService MatchService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var matchService = serviceProvider.GetRequiredService<IMatchService>();
        return (dbContext, matchService);
    }

    private static DateOnly FirstChangeableDate => TestData.Today.AddDays(MatchBookingRules.MinDaysAhead);

    private Match AddMatch(
        PlayOnDbContext dbContext,
        DateOnly? date = null,
        TimeOnly? startsAt = null,
        MatchStatus status = MatchStatus.Open,
        ApplicationUser? organiser = null,
        Sport? sport = null,
        Court? court = null,
        string? title = null,
        string city = "Sofia",
        string? venueName = null,
        int minPlayers = 2,
        int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner,
        SkillLevel maxSkill = SkillLevel.Advanced,
        int durationMinutes = 60,
        decimal pricePerPlayer = 10m,
        bool matchDeleted = false,
        bool venueDeleted = false)
    {
        sport ??= TestData.NewSport();
        court ??= TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date ?? TestData.Today.AddDays(10), startsAt, venueName, city, isDeleted: venueDeleted);
        var match = TestData.NewMatch(
            organiser ?? Organiser, sport, court, venue, title, status, minPlayers, maxPlayers,
            minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted);
        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
        return match;
    }

    private static List<MatchParticipant> AddParticipants(
        PlayOnDbContext dbContext, Match match, ParticipantStatus status, int count)
    {
        var participants = Enumerable.Range(0, count)
            .Select(_ => AddParticipant(dbContext, match, TestData.NewUser(), status))
            .ToList();
        return participants;
    }

    private static MatchParticipant AddParticipant(
        PlayOnDbContext dbContext, Match match, ApplicationUser user, ParticipantStatus status)
    {
        var participant = TestData.AddParticipant(match, user, status);
        dbContext.MatchParticipants.Add(participant);
        dbContext.SaveChanges();
        return participant;
    }

    private static Match AddEventlessMatch(
        PlayOnDbContext dbContext, ApplicationUser organiser, string title, MatchStatus status = MatchStatus.Open)
    {
        var match = new Match
        {
            Id = Guid.NewGuid(),
            OrganiserId = organiser.Id,
            Organiser = organiser,
            Title = title,
            DurationMinutes = 60,
            MinPlayers = 2,
            MaxPlayers = 4,
            PricePerPlayer = 10m,
            Status = status,
            IsDeleted = false,
            Event = null,
            RowVersion = [1, 2, 3, 4, 5, 6, 7, 8]
        };
        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
        return match;
    }

    private readonly ApplicationUser stranger = TestData.NewUser("Stranger");

    private static MatchUpdateRequestData ValidUpdate(Match match, Guid userId, bool isAdmin = false) => new()
    {
        MatchId = match.Id,
        UserId = userId,
        UserIsAdmin = isAdmin,
        RowVersion = match.RowVersion,
        Title = "Updated title",
        Description = "Updated description",
        DurationMinutes = 90,
        MinPlayers = 3,
        MaxPlayers = 6,
        MinSkill = SkillLevel.Intermediate,
        MaxSkill = SkillLevel.Advanced,
        PricePerPlayer = 15m
    };

    // ---------------- GetForEditAsync ----------------

    /// <summary>Verifies GetForEditAsync UnknownDeletedOrEventlessMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_UnknownDeletedOrEventlessMatch_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var deleted = AddMatch(dbContext, matchDeleted: true);
        var eventless = AddEventlessMatch(dbContext, Organiser, "x");

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id, eventless.Id })
        {
            var response = await matchService.GetForEditAsync(id, Organiser.Id, true);
            ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
        }
    }

    /// <summary>Verifies GetForEditAsync UserWhoIsNotTheOrganiser IsForbidden behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_UserWhoIsNotTheOrganiser_IsForbidden()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.GetForEditAsync(match.Id, stranger.Id, userIsAdmin: false);

        ResponseAssert.HasStatus(response, ServiceStatus.Forbidden);
    }

    /// <summary>Verifies GetForEditAsync Organiser GetsTheEditData behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_Organiser_GetsTheEditData()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle);
        var court = TestData.NewCourt("Court 1", 12, sports: sport);
        var match = AddMatch(dbContext,
            FirstChangeableDate.AddDays(4), new TimeOnly(19, 0), sport: sport, court: court, title: "Padel night",
            city: "Varna", venueName: "Padel Club", minPlayers: 2, maxPlayers: 6, minSkill: SkillLevel.Intermediate,
            durationMinutes: 90, pricePerPlayer: 12.5m);
        match.Description = "Bring a racket";
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 3);
        AddParticipants(dbContext, match, ParticipantStatus.Waitlisted, 2);

        var response = await matchService.GetForEditAsync(match.Id, Organiser.Id, false);

        ResponseAssert.IsSuccess(response);
        var data = response.ResponseData;
        Assert.AreEqual(match.Id, data.Id);
        Assert.AreEqual("Padel night", data.Title);
        Assert.AreEqual("Bring a racket", data.Description);
        Assert.AreEqual(90, data.DurationMinutes);
        Assert.AreEqual(2, data.MinPlayers);
        Assert.AreEqual(6, data.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, data.MinSkill);
        Assert.AreEqual(match.MaxSkill, data.MaxSkill);
        Assert.AreEqual(12.5m, data.PricePerPlayer);
        CollectionAssert.AreEqual(match.RowVersion, data.RowVersion);
        var display = data.EditDisplayDataResponseModel;
        Assert.AreEqual("Padel", display.SportName);
        Assert.AreEqual(SportIcon.TableTennisPaddle, display.SportIcon);
        Assert.AreEqual("Court 1", display.CourtName);
        Assert.AreEqual(12, display.CourtCapacity);
        Assert.AreEqual("Padel Club", display.VenueName);
        Assert.AreEqual("Varna", display.City);
        Assert.AreEqual(FirstChangeableDate.AddDays(4), display.Date);
        Assert.AreEqual(new TimeOnly(19, 0), display.StartsAt);
        Assert.AreEqual(3, display.JoinedCount);
    }

    /// <summary>Verifies GetForEditAsync Administrator CanEditAnyMatch behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_Administrator_CanEditAnyMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.GetForEditAsync(match.Id, stranger.Id, userIsAdmin: true);

        ResponseAssert.IsSuccess(response);
    }

    /// <summary>Verifies GetForEditAsync WithinTheLockPeriod ReturnsTimeLockedWithTheData behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_WithinTheLockPeriod_ReturnsTimeLockedWithTheData()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate.AddDays(-1), title: "Soon");

        var response = await matchService.GetForEditAsync(match.Id, Organiser.Id, false);

        ResponseAssert.HasStatus(response, ServiceStatus.TimeLocked);
        Assert.AreEqual("Soon", response.ResponseData.Title);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    /// <summary>Verifies GetForEditAsync CancelledOrCompletedMatch IsLocked behavior.</summary>
    [DataRow(MatchStatus.Completed)]
    public async Task GetForEditAsync_CancelledOrCompletedMatch_IsLocked(MatchStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, status: status);

        var response = await matchService.GetForEditAsync(match.Id, Organiser.Id, false);

        ResponseAssert.HasStatus(response, ServiceStatus.TimeLocked);
    }

    // ---------------- GetEditDisplayDataAsync ----------------

    /// <summary>Verifies GetEditDisplayDataAsync ChecksExistenceAndAccess behavior.</summary>
    [TestMethod]
    public async Task GetEditDisplayDataAsync_ChecksExistenceAndAccess()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var notFound = await matchService.GetEditDisplayDataAsync(Guid.NewGuid(), Organiser.Id, false);
        var forbidden = await matchService.GetEditDisplayDataAsync(match.Id, stranger.Id, false);

        ResponseAssert.HasStatus(notFound, ServiceStatus.NotFound);
        ResponseAssert.HasStatus(forbidden, ServiceStatus.Forbidden);
    }

    /// <summary>Verifies GetEditDisplayDataAsync ReturnsTheDisplayData EvenWhenTheMatchIsLocked behavior.</summary>
    [TestMethod]
    public async Task GetEditDisplayDataAsync_ReturnsTheDisplayData_EvenWhenTheMatchIsLocked()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate.AddDays(-1), venueName: "Locked hall");
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 2);

        var response = await matchService.GetEditDisplayDataAsync(match.Id, Organiser.Id, false);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual("Locked hall", response.ResponseData.VenueName);
        Assert.AreEqual(2, response.ResponseData.JoinedCount);
    }

    // ---------------- UpdateAsync: validation ----------------

    /// <summary>Verifies UpdateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => matchService.UpdateAsync(null!));
    }

    /// <summary>Verifies UpdateAsync TitleTooShortAfterTrimming IsInvalid behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_TitleTooShortAfterTrimming_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = ValidUpdate(match, Organiser.Id);
        request.Title = "   ab   ";

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies UpdateAsync MinimumAbovePlayersMaximumOrSkillMaximum IsInvalid behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_MinimumAbovePlayersMaximumOrSkillMaximum_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var players = ValidUpdate(match, Organiser.Id);
        players.MinPlayers = 7;
        players.MaxPlayers = 5;
        var skill = ValidUpdate(match, Organiser.Id);
        skill.MinSkill = SkillLevel.Advanced;
        skill.MaxSkill = SkillLevel.Beginner;

        ResponseAssert.ContainsError(
            await matchService.UpdateAsync(players), "Minimum players cannot be more than maximum players.");
        ResponseAssert.ContainsError(
            await matchService.UpdateAsync(skill), "Minimum skill cannot be higher than maximum skill.");
    }

    [TestMethod]
    [DataRow(25)]   // below the minimum duration
    [DataRow(200)]  // above the maximum duration
    /// <summary>Verifies UpdateAsync InvalidDuration IsInvalid behavior.</summary>
    [DataRow(50)]   // not a multiple of the step
    public async Task UpdateAsync_InvalidDuration_IsInvalid(int minutes)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = ValidUpdate(match, Organiser.Id);
        request.DurationMinutes = minutes;

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    [TestMethod]
    [DataRow(-1)]
    /// <summary>Verifies UpdateAsync PriceOutOfRange IsInvalid behavior.</summary>
    [DataRow(501)]
    public async Task UpdateAsync_PriceOutOfRange_IsInvalid(int price)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = ValidUpdate(match, Organiser.Id);
        request.PricePerPlayer = price;

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    // ---------------- UpdateAsync: rules ----------------

    /// <summary>Verifies UpdateAsync UnknownMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UnknownMatch_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = ValidUpdate(match, Organiser.Id);
        request.MatchId = Guid.NewGuid();

        ResponseAssert.HasStatus(await matchService.UpdateAsync(request), ServiceStatus.NotFound);
    }

    /// <summary>Verifies UpdateAsync UserWhoIsNotTheOrganiser IsForbidden behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UserWhoIsNotTheOrganiser_IsForbidden()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var originalTitle = match.Title;

        var response = await matchService.UpdateAsync(ValidUpdate(match, stranger.Id));

        ResponseAssert.HasStatus(response, ServiceStatus.Forbidden);
        var persistedTitle = await dbContext.Matches.AsNoTracking().Where(x => x.Id == match.Id).Select(x => x.Title).SingleAsync();
        Assert.AreEqual(originalTitle, persistedTitle);
    }

    /// <summary>Verifies UpdateAsync WithinTheLockPeriod ReturnsTimeLocked behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_WithinTheLockPeriod_ReturnsTimeLocked()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate.AddDays(-1));
        var originalTitle = match.Title;

        var response = await matchService.UpdateAsync(ValidUpdate(match, Organiser.Id));

        ResponseAssert.HasStatus(response, ServiceStatus.TimeLocked);
        Assert.AreEqual(match.Id, response.ResponseData);
        Assert.AreEqual(originalTitle, await dbContext.Matches.AsNoTracking().Where(x => x.Id == match.Id).Select(x => x.Title).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync MaximumBelowTheNumberOfJoinedPlayers IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_MaximumBelowTheNumberOfJoinedPlayers_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, maxPlayers: 8);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 5);
        var request = ValidUpdate(match, Organiser.Id);
        request.MinPlayers = 2;
        request.MaxPlayers = 4;

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.IsInvalid(
            response, string.Format(MatchMessages.MaxPlayersBelowJoinedFormat, 5), nameof(request.MaxPlayers));
    }

    /// <summary>Verifies UpdateAsync MaximumEqualToTheNumberOfJoinedPlayers IsAllowed behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_MaximumEqualToTheNumberOfJoinedPlayers_IsAllowed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, maxPlayers: 8);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 4);
        AddParticipants(dbContext, match, ParticipantStatus.Waitlisted, 3); // waitlisted players do not count
        var request = ValidUpdate(match, Organiser.Id);
        request.MinPlayers = 2;
        request.MaxPlayers = 4;

        ResponseAssert.IsSuccess(await matchService.UpdateAsync(request));
    }

    /// <summary>Verifies UpdateAsync MaximumAboveTheCourtCapacity IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_MaximumAboveTheCourtCapacity_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var sport = TestData.NewSport();
        var court = TestData.NewCourt(capacity: 6, sports: sport);
        var match = AddMatch(dbContext, sport: sport, court: court);
        var request = ValidUpdate(match, Organiser.Id);
        request.MaxPlayers = 7;

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.IsInvalid(response, string.Format(MatchMessages.CourtCapacityFormat, 6), nameof(request.MaxPlayers));
    }

    /// <summary>Verifies UpdateAsync Organiser UpdatesTheMatchAndChecksTheRowVersion behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_Organiser_UpdatesTheMatchAndChecksTheRowVersion()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = ValidUpdate(match, Organiser.Id);
        request.Title = "  Updated title  ";

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData);
        Assert.AreEqual("Updated title", match.Title);
        Assert.AreEqual("Updated description", match.Description);
        Assert.AreEqual(90, match.DurationMinutes);
        Assert.AreEqual(3, match.MinPlayers);
        Assert.AreEqual(6, match.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, match.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, match.MaxSkill);
        Assert.AreEqual(15m, match.PricePerPlayer);
        CollectionAssert.AreEqual(match.RowVersion, (await matchService.GetForEditAsync(match.Id, Organiser.Id, false)).ResponseData.RowVersion);
    }

    /// <summary>Verifies UpdateAsync Administrator CanUpdateAnyMatch behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_Administrator_CanUpdateAnyMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.UpdateAsync(ValidUpdate(match, stranger.Id, isAdmin: true));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual("Updated title", match.Title);
    }

    /// <summary>Verifies UpdateAsync WhenSomeoneElseChangedTheMatch ReturnsAConflict behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_WhenSomeoneElseChangedTheMatch_ReturnsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = ValidUpdate(match, Organiser.Id);
        request.RowVersion = [9, 9, 9];

        var response = await matchService.UpdateAsync(request);

        ResponseAssert.HasStatus(response, ServiceStatus.Conflict);
    }
}
