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

/// <summary>Provides tests for MatchServiceCancelTests.</summary>
[TestClass]
public sealed class MatchServiceCancelTests : PlayOnServiceTest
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

    private static MatchCancelRequestData Request(Match match, Guid userId, bool isAdmin = false, string reason = "The field is flooded") => new()
    {
        MatchId = match.Id,
        UserId = userId,
        UserIsAdmin = isAdmin,
        Reason = reason
    };

    // ---------------- GetForCancelAsync ----------------

    /// <summary>Verifies GetForCancelAsync UnknownDeletedOrEventlessMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetForCancelAsync_UnknownDeletedOrEventlessMatch_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var deleted = AddMatch(dbContext, matchDeleted: true);
        var eventless = AddEventlessMatch(dbContext, Organiser, "x");

        foreach (var id in new[] { Guid.NewGuid(), deleted.Id, eventless.Id })
        {
            ResponseAssert.HasStatus(await matchService.GetForCancelAsync(id, Organiser.Id, true), ServiceStatus.NotFound);
        }
    }

    /// <summary>Verifies GetForCancelAsync UserWhoIsNotTheOrganiser IsForbidden behavior.</summary>
    [TestMethod]
    public async Task GetForCancelAsync_UserWhoIsNotTheOrganiser_IsForbidden()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.GetForCancelAsync(match.Id, stranger.Id, false);

        ResponseAssert.HasStatus(response, ServiceStatus.Forbidden);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    /// <summary>Verifies GetForCancelAsync MatchThatIsNotActive IsForbidden behavior.</summary>
    [DataRow(MatchStatus.Completed)]
    public async Task GetForCancelAsync_MatchThatIsNotActive_IsForbidden(MatchStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, status: status);

        var response = await matchService.GetForCancelAsync(match.Id, Organiser.Id, false);

        ResponseAssert.HasStatus(response, ServiceStatus.Forbidden);
    }

    /// <summary>Verifies GetForCancelAsync Organiser GetsTheSummary behavior.</summary>
    [TestMethod]
    public async Task GetForCancelAsync_Organiser_GetsTheSummary()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, TestData.Today.AddDays(9), new TimeOnly(20, 0), title: "Derby", venueName: "Big Arena");
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 3);
        AddParticipants(dbContext, match, ParticipantStatus.Waitlisted, 2);

        var response = await matchService.GetForCancelAsync(match.Id, Organiser.Id, false);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual("Derby", response.ResponseData.Title);
        Assert.AreEqual("Big Arena", response.ResponseData.VenueName);
        Assert.AreEqual(TestData.Today.AddDays(9), response.ResponseData.Date);
        Assert.AreEqual(new TimeOnly(20, 0), response.ResponseData.StartsAt);
        Assert.AreEqual(3, response.ResponseData.JoinedCount);
    }

    /// <summary>Verifies GetForCancelAsync Administrator CanCancelAnyMatch behavior.</summary>
    [TestMethod]
    public async Task GetForCancelAsync_Administrator_CanCancelAnyMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        ResponseAssert.IsSuccess(await matchService.GetForCancelAsync(match.Id, stranger.Id, true));
    }

    /// <summary>Verifies GetForCancelAsync WithinTheLockPeriod ReturnsTimeLockedWithTheSummary behavior.</summary>
    [TestMethod]
    public async Task GetForCancelAsync_WithinTheLockPeriod_ReturnsTimeLockedWithTheSummary()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate.AddDays(-1), title: "Soon");
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 2);

        var response = await matchService.GetForCancelAsync(match.Id, Organiser.Id, false);

        ResponseAssert.HasStatus(response, ServiceStatus.TimeLocked);
        Assert.AreEqual("Soon", response.ResponseData.Title);
        Assert.AreEqual(2, response.ResponseData.JoinedCount);
    }

    // ---------------- CancelAsync: validation ----------------

    /// <summary>Verifies CancelAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => matchService.CancelAsync(null!));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("ab")]
    /// <summary>Verifies CancelAsync ReasonTooShort IsInvalid behavior.</summary>
    [DataRow("  ab  ")]
    public async Task CancelAsync_ReasonTooShort_IsInvalid(string reason)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.CancelAsync(Request(match, Organiser.Id, reason: reason));

        ResponseAssert.IsInvalidInput(response);
        Assert.AreEqual(MatchStatus.Open, match.Status);
    }

    /// <summary>Verifies CancelAsync ReasonOfTheMinimumLengthAfterTrimming IsAccepted behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_ReasonOfTheMinimumLengthAfterTrimming_IsAccepted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var reason = new string('x', PlayOn.Common.EntityConstants.MatchConstants.CancelReasonMinLength);

        var response = await matchService.CancelAsync(Request(match, Organiser.Id, reason: $"  {reason}  "));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(reason, match.CancelReason);
    }

    // ---------------- CancelAsync: rules ----------------

    /// <summary>Verifies CancelAsync UnknownMatch ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_UnknownMatch_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        var request = Request(match, Organiser.Id);
        request.MatchId = Guid.NewGuid();

        ResponseAssert.HasStatus(await matchService.CancelAsync(request), ServiceStatus.NotFound);
    }

    /// <summary>Verifies CancelAsync UserWhoIsNotTheOrganiser IsForbidden behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_UserWhoIsNotTheOrganiser_IsForbidden()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.CancelAsync(Request(match, stranger.Id));

        ResponseAssert.HasStatus(response, ServiceStatus.Forbidden);
        Assert.AreEqual(MatchStatus.Open, match.Status);
    }

    /// <summary>Verifies CancelAsync WithinTheLockPeriod ReturnsTimeLocked behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_WithinTheLockPeriod_ReturnsTimeLocked()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, FirstChangeableDate.AddDays(-1));

        var response = await matchService.CancelAsync(Request(match, Organiser.Id));

        ResponseAssert.HasStatus(response, ServiceStatus.TimeLocked);
        Assert.AreEqual(match.Id, response.ResponseData);
        Assert.AreEqual(MatchStatus.Open, match.Status);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    /// <summary>Verifies CancelAsync MatchThatIsAlreadyClosed IsAConflict behavior.</summary>
    [DataRow(MatchStatus.Completed)]
    public async Task CancelAsync_MatchThatIsAlreadyClosed_IsAConflict(MatchStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, status: status);

        var response = await matchService.CancelAsync(Request(match, Organiser.Id));

        ResponseAssert.IsConflict(response, MatchMessages.NotChangeable);
    }

    // ---------------- CancelAsync: outcome ----------------

    [TestMethod]
    [DataRow(MatchStatus.Open)]
    /// <summary>Verifies CancelAsync Organiser CancelsTheMatchWithATrimmedReason behavior.</summary>
    [DataRow(MatchStatus.Confirmed)]
    public async Task CancelAsync_Organiser_CancelsTheMatchWithATrimmedReason(MatchStatus status)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, status: status);

        var response = await matchService.CancelAsync(Request(match, Organiser.Id, reason: "  Field is flooded  "));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData);
        Assert.AreEqual(MatchStatus.Cancelled, match.Status);
        Assert.AreEqual("Field is flooded", match.CancelReason);

    }

    /// <summary>Verifies CancelAsync Administrator CanCancelAnyMatch behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_Administrator_CanCancelAnyMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        var response = await matchService.CancelAsync(Request(match, stranger.Id, isAdmin: true));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(MatchStatus.Cancelled, match.Status);
    }

    /// <summary>Verifies CancelAsync NotifiesJoinedAndWaitlistedPlayersButNotTheCanceller behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_NotifiesJoinedAndWaitlistedPlayersButNotTheCanceller()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext, title: "Derby");
        AddParticipant(dbContext, match, Organiser, ParticipantStatus.Joined);
        var joined = AddParticipant(dbContext, match, TestData.NewUser(), ParticipantStatus.Joined);
        var waitlisted = AddParticipant(dbContext, match, TestData.NewUser(), ParticipantStatus.Waitlisted);
        AddParticipant(dbContext, match, TestData.NewUser(), ParticipantStatus.Cancelled);
        AddParticipant(dbContext, match, TestData.NewUser(), ParticipantStatus.Attended);


        var response = await matchService.CancelAsync(Request(match, Organiser.Id, reason: "Heavy rain"));

        ResponseAssert.IsSuccess(response);
        var notifications = await dbContext.Notifications.AsNoTracking().ToListAsync();
        CollectionAssert.AreEquivalent(
            new[] { joined.UserId, waitlisted.UserId },
            notifications.Select(x => x.UserId).ToList());
        foreach (var notification in notifications)
        {
            Assert.AreEqual(NotificationType.MatchCancelled, notification.Type);
            Assert.AreEqual(string.Format(MatchMessages.CancelledNotificationFormat, "Derby", "Heavy rain"), notification.Message);
            Assert.AreEqual(match.Id, notification.MatchId);
            Assert.IsFalse(notification.IsRead);
            Assert.AreEqual(TestData.Now, notification.CreatedOn);
        }
    }

    /// <summary>Verifies CancelAsync AdministratorWhoIsNotAParticipant NotifiesEveryParticipant behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_AdministratorWhoIsNotAParticipant_NotifiesEveryParticipant()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 2);

        await matchService.CancelAsync(Request(match, stranger.Id, isAdmin: true));

        Assert.AreEqual(2, await dbContext.Notifications.CountAsync());
    }

    /// <summary>Verifies CancelAsync MatchWithoutPlayers CreatesNoNotifications behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_MatchWithoutPlayers_CreatesNoNotifications()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);

        ResponseAssert.IsSuccess(await matchService.CancelAsync(Request(match, Organiser.Id)));

        Assert.AreEqual(0, await dbContext.Notifications.CountAsync());
    }

    /// <summary>Verifies CancelAsync OnlyNotifiesPlayersOfThatMatch behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_OnlyNotifiesPlayersOfThatMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 1);
        var other = AddMatch(dbContext);
        AddParticipants(dbContext, other, ParticipantStatus.Joined, 3);

        await matchService.CancelAsync(Request(match, Organiser.Id));

        Assert.AreEqual(1, await dbContext.Notifications.CountAsync());
    }

    /// <summary>Verifies CancelAsync WhenSomeoneElseChangedTheMatch ReturnsAConflictAndSendsNothing behavior.</summary>
    [TestMethod]
    public async Task CancelAsync_WhenSomeoneElseChangedTheMatch_ReturnsAConflictAndSendsNothing()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.Add(stranger);
        dbContext.SaveChanges();
        var match = AddMatch(dbContext);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 2);
        await dbContext.Database.ExecuteSqlRawAsync("CREATE TRIGGER IgnoreMatchUpdate BEFORE UPDATE ON Matches BEGIN SELECT RAISE(IGNORE); END;");

        var response = await matchService.CancelAsync(Request(match, Organiser.Id));

        ResponseAssert.HasStatus(response, ServiceStatus.Conflict);
        Assert.AreEqual(0, await dbContext.Notifications.CountAsync(), "Nothing may be sent when the save fails.");
    }
}
