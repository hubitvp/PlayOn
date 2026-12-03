using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Data;
using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for MatchServiceDetailsTests.</summary>
[TestClass]
public sealed class MatchServiceDetailsTests : PlayOnServiceTest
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

    private readonly ApplicationUser player = TestData.NewUser("Player");

    private async Task<Data.Match.ResponseModels.MatchDetailsResponseModel> DetailsAsync(
        IMatchService matchService, Match match, Guid? userId, bool isAdmin = false)
    {
        var response = await matchService.GetDetailsAsync(match.Id, userId, isAdmin);
        ResponseAssert.IsSuccess(response);
        return response.ResponseData;
    }

    // ---------------- not found ----------------

    /// <summary>Verifies GetDetailsAsync UnknownDeletedOrEventlessMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_UnknownDeletedOrEventlessMatch_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var deleted = AddMatch(dbContext, matchDeleted: true);
        var eventless = AddEventlessMatch(dbContext, Organiser, "No event");


        var unknown = await matchService.GetDetailsAsync(Guid.NewGuid(), null, false);
        var deletedResponse = await matchService.GetDetailsAsync(deleted.Id, null, false);
        var eventlessResponse = await matchService.GetDetailsAsync(eventless.Id, null, false);

        ResponseAssert.HasStatus(unknown, ServiceStatus.NotFound);
        ResponseAssert.HasStatus(deletedResponse, ServiceStatus.NotFound);
        ResponseAssert.HasStatus(eventlessResponse, ServiceStatus.NotFound);
    }

    // ---------------- mapping ----------------

    /// <summary>Verifies GetDetailsAsync MapsTheMatch behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_MapsTheMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle);
        var court = TestData.NewCourt("Court 1", 12, surface: Surface.Hardwood, sports: sport);
        var organiser = TestData.NewUser("Olga", reliabilityScore: 91);
        var match = AddMatch(dbContext,
            TestData.Today.AddDays(8), new TimeOnly(19, 0), MatchStatus.Confirmed, organiser, sport, court,
            title: "Padel night", city: "Varna", venueName: "Padel Club", minPlayers: 2, maxPlayers: 6,
            minSkill: SkillLevel.Intermediate, maxSkill: SkillLevel.Advanced, durationMinutes: 90, pricePerPlayer: 12.5m);
        match.Description = "Bring your racket";
        match.Event!.Venue.Address = "7 Sea Road";
        dbContext.SaveChanges();

        var details = await DetailsAsync(matchService, match, null);

        Assert.AreEqual(match.Id, details.Id);
        Assert.AreEqual("Padel night", details.Title);
        Assert.AreEqual("Bring your racket", details.Description);
        Assert.AreEqual(MatchStatus.Confirmed, details.Status);
        Assert.IsNull(details.CancelReason);
        Assert.AreEqual(90, details.DurationMinutes);
        Assert.AreEqual(2, details.MinPlayers);
        Assert.AreEqual(6, details.MaxPlayers);
        Assert.AreEqual(SkillLevel.Intermediate, details.MinSkill);
        Assert.AreEqual(SkillLevel.Advanced, details.MaxSkill);
        Assert.AreEqual(12.5m, details.PricePerPlayer);
        Assert.AreEqual("Olga", details.OrganiserName);
        Assert.AreEqual(91, details.OrganiserReliability);
        Assert.AreEqual("Padel", details.SportName);
        Assert.AreEqual(SportIcon.TableTennisPaddle, details.SportIcon);
        Assert.AreEqual("Court 1", details.CourtName);
        Assert.AreEqual(Surface.Hardwood, details.Surface);
        Assert.AreEqual(12, details.CourtCapacity);
        Assert.AreEqual("Padel Club", details.VenueName);
        Assert.AreEqual("7 Sea Road", details.Address);
        Assert.AreEqual("Varna", details.City);
        Assert.AreEqual(TestData.Today.AddDays(8), details.Date);
        Assert.AreEqual(new TimeOnly(19, 0), details.StartsAt);
        Assert.AreEqual(match.Event.Venue.ClosesAt, details.ClosesAt);
    }

    /// <summary>Verifies GetDetailsAsync CountsPlayersAndListsParticipants behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_CountsPlayersAndListsParticipants()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipant(dbContext, match, TestData.NewUser("Joined"), ParticipantStatus.Joined);
        AddParticipant(dbContext, match, TestData.NewUser("Attended"), ParticipantStatus.Attended);
        AddParticipant(dbContext, match, TestData.NewUser("No show"), ParticipantStatus.NoShow);
        AddParticipant(dbContext, match, TestData.NewUser("Waiting one"), ParticipantStatus.Waitlisted);
        AddParticipant(dbContext, match, TestData.NewUser("Waiting two"), ParticipantStatus.Waitlisted);
        AddParticipant(dbContext, match, TestData.NewUser("Left"), ParticipantStatus.Cancelled);
        var organiserParticipant = AddParticipant(dbContext, match, Organiser, ParticipantStatus.Joined);


        var details = await DetailsAsync(matchService, match, null);

        Assert.AreEqual(4, details.Joined, "Joined, attended, no-show and the organiser.");
        Assert.AreEqual(2, details.Waitlisted);
        Assert.AreEqual(6, details.Participants.Count, "Players who left are not listed.");
        Assert.IsFalse(details.Participants.Any(x => x.Status == ParticipantStatus.Cancelled));
        var organiserEntry = details.Participants.Single(x => x.UserId == organiserParticipant.UserId);
        Assert.IsTrue(organiserEntry.IsOrganiser);
        Assert.AreEqual(1, details.Participants.Count(x => x.IsOrganiser));
        Assert.AreEqual("Organiser", organiserEntry.DisplayName);
        Assert.AreEqual(ParticipantStatus.Joined, organiserEntry.Status);
    }

    // ---------------- what the current user can do ----------------

    /// <summary>Verifies GetDetailsAsync Anonymous CanOnlyLook behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_Anonymous_CanOnlyLook()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var details = await DetailsAsync(matchService, match, null);

        Assert.IsNull(details.CurrentUserStatus);
        Assert.IsFalse(details.CanJoin);
        Assert.IsFalse(details.CanLeave);
        Assert.IsFalse(details.CanManage);
        Assert.IsFalse(details.CanTakeAttendance);
        Assert.IsFalse(details.CanRate);
    }

    /// <summary>Verifies GetDetailsAsync UserWhoHasNotJoined CanJoin behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_UserWhoHasNotJoined_CanJoin()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var details = await DetailsAsync(matchService, match, player.Id);

        Assert.IsNull(details.CurrentUserStatus);
        Assert.IsTrue(details.CanJoin);
        Assert.IsFalse(details.CanLeave);
        Assert.IsFalse(details.CanManage);
    }

    [TestMethod]
    [DataRow(ParticipantStatus.Joined)]
    /// <summary>Verifies GetDetailsAsync ActiveParticipant CanLeaveButNotJoinAgain behavior.</summary>
    [DataRow(ParticipantStatus.Waitlisted)]
    public async Task GetDetailsAsync_ActiveParticipant_CanLeaveButNotJoinAgain(ParticipantStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipant(dbContext, match, player, status);


        var details = await DetailsAsync(matchService, match, player.Id);

        Assert.AreEqual(status, details.CurrentUserStatus);
        Assert.IsTrue(details.CanLeave);
        Assert.IsFalse(details.CanJoin);
    }

    /// <summary>Verifies GetDetailsAsync UserWhoLeft IsNotListedAndCanJoinAgain behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_UserWhoLeft_IsNotListedAndCanJoinAgain()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipant(dbContext, match, player, ParticipantStatus.Cancelled);


        var details = await DetailsAsync(matchService, match, player.Id);

        Assert.IsNull(details.CurrentUserStatus);
        Assert.IsTrue(details.CanJoin);
        Assert.IsFalse(details.CanLeave);
        Assert.AreEqual(0, details.Participants.Count);
    }

    [TestMethod]
    [DataRow(ParticipantStatus.Attended)]
    /// <summary>Verifies GetDetailsAsync InactiveParticipant CanNeitherJoinNorLeave behavior.</summary>
    [DataRow(ParticipantStatus.NoShow)]
    public async Task GetDetailsAsync_InactiveParticipant_CanNeitherJoinNorLeave(ParticipantStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipant(dbContext, match, player, status);


        var details = await DetailsAsync(matchService, match, player.Id);

        Assert.AreEqual(status, details.CurrentUserStatus);
        Assert.IsFalse(details.CanJoin);
        Assert.IsFalse(details.CanLeave);
    }

    /// <summary>Verifies GetDetailsAsync Organiser CanManageButNotLeave behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_Organiser_CanManageButNotLeave()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipant(dbContext, match, Organiser, ParticipantStatus.Joined);


        var details = await DetailsAsync(matchService, match, Organiser.Id);

        Assert.IsTrue(details.CanManage);
        Assert.IsFalse(details.CanLeave);
    }

    /// <summary>Verifies GetDetailsAsync Administrator CanManageAnyMatch behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_Administrator_CanManageAnyMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var details = await DetailsAsync(matchService, match, player.Id, isAdmin: true);

        Assert.IsTrue(details.CanManage);
    }

    /// <summary>Verifies GetDetailsAsync WithinTheLockPeriod NothingCanBeChanged behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_WithinTheLockPeriod_NothingCanBeChanged()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate.AddDays(-1));
        AddParticipant(dbContext, match, player, ParticipantStatus.Joined);


        var asPlayer = await DetailsAsync(matchService, match, player.Id);
        var asOrganiser = await DetailsAsync(matchService, match, Organiser.Id);
        var otherUser = TestData.NewUser();
        dbContext.Users.Add(otherUser);
        dbContext.SaveChanges();
        var other = await DetailsAsync(matchService, match, otherUser.Id);

        Assert.IsFalse(asPlayer.CanLeave);
        Assert.IsFalse(asOrganiser.CanManage);
        Assert.IsFalse(other.CanJoin);
    }

    /// <summary>Verifies GetDetailsAsync FirstChangeableDay StillAllowsChanges behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_FirstChangeableDay_StillAllowsChanges()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate);

        var details = await DetailsAsync(matchService, match, Organiser.Id);

        Assert.IsTrue(details.CanManage);
        Assert.IsTrue(details.CanJoin);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    /// <summary>Verifies GetDetailsAsync CancelledOrCompletedMatch CannotBeChanged behavior.</summary>
    [DataRow(MatchStatus.Completed)]
    public async Task GetDetailsAsync_CancelledOrCompletedMatch_CannotBeChanged(MatchStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, status: status);

        var details = await DetailsAsync(matchService, match, Organiser.Id);

        Assert.IsFalse(details.CanManage);
        Assert.IsFalse(details.CanJoin);
    }

    /// <summary>Verifies GetDetailsAsync ShowsTheCancellationReason behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_ShowsTheCancellationReason()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, status: MatchStatus.Cancelled);
        match.CancelReason = "Field is flooded";
        dbContext.SaveChanges();
var details = await DetailsAsync(matchService, match, null);

        Assert.AreEqual("Field is flooded", details.CancelReason);
    }

    // ---------------- attendance and rating ----------------

    /// <summary>Verifies GetDetailsAsync AttendanceCanBeTakenOnceTheMatchHasEnded behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_AttendanceCanBeTakenOnceTheMatchHasEnded()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var ended = AddMatch(dbContext, TestData.Today, new TimeOnly(10, 0), durationMinutes: 60); // ended at 11:00, now is 12:00
        var running = AddMatch(dbContext, TestData.Today, new TimeOnly(11, 30), durationMinutes: 60);
        var future = AddMatch(dbContext, TestData.Today.AddDays(3));

        Assert.IsTrue((await DetailsAsync(matchService, ended, Organiser.Id)).CanTakeAttendance);
        Assert.IsFalse((await DetailsAsync(matchService, running, Organiser.Id)).CanTakeAttendance);
        Assert.IsFalse((await DetailsAsync(matchService, future, Organiser.Id)).CanTakeAttendance);
    }

    /// <summary>Verifies GetDetailsAsync AttendanceIsOnlyForManagersAndForMatchesThatAreNotYetClosed behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_AttendanceIsOnlyForManagersAndForMatchesThatAreNotYetClosed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var ended = AddMatch(dbContext, TestData.Today.AddDays(-1));
        var endedAndCancelled = AddMatch(dbContext, TestData.Today.AddDays(-1), status: MatchStatus.Cancelled);
        var endedAndCompleted = AddMatch(dbContext, TestData.Today.AddDays(-1), status: MatchStatus.Completed);

        Assert.IsFalse((await DetailsAsync(matchService, ended, player.Id)).CanTakeAttendance, "A regular player cannot.");
        Assert.IsTrue((await DetailsAsync(matchService, ended, player.Id, isAdmin: true)).CanTakeAttendance);
        Assert.IsFalse((await DetailsAsync(matchService, endedAndCancelled, Organiser.Id)).CanTakeAttendance);
        Assert.IsFalse((await DetailsAsync(matchService, endedAndCompleted, Organiser.Id)).CanTakeAttendance);
    }

    /// <summary>Verifies GetDetailsAsync PlayersWhoAttendedCanRateOnceTheMatchIsCompleted behavior.</summary>
    [TestMethod]
    public async Task GetDetailsAsync_PlayersWhoAttendedCanRateOnceTheMatchIsCompleted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(player);
        dbContext.SaveChanges();
        var completed = AddMatch(dbContext, TestData.Today.AddDays(-1), status: MatchStatus.Completed);
        AddParticipant(dbContext, completed, player, ParticipantStatus.Attended);
        AddParticipant(dbContext, completed, TestData.NewUser("Absent"), ParticipantStatus.NoShow);
        var absent = completed.Participants.Last().User;


        var open = AddMatch(dbContext, TestData.Today.AddDays(-1));
        AddParticipant(dbContext, open, player, ParticipantStatus.Attended);


        Assert.IsTrue((await DetailsAsync(matchService, completed, player.Id)).CanRate);
        Assert.IsFalse((await DetailsAsync(matchService, completed, absent.Id)).CanRate);
        Assert.IsFalse((await DetailsAsync(matchService, completed, null)).CanRate);
        Assert.IsFalse((await DetailsAsync(matchService, open, player.Id)).CanRate, "The match is not completed yet.");
    }
}
