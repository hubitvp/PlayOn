using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data.Match.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for MatchServiceCreateTests.</summary>
[TestClass]
public sealed class MatchServiceCreateTests : PlayOnServiceTest
{
    private readonly ApplicationUser Organiser = TestData.NewUser("Organiser");

    private static async Task<(PlayOnDbContext DbContext, IMatchService MatchService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        dbContext.SavingChanges += (_, _) =>
        {
            foreach (var entry in dbContext.ChangeTracker.Entries<Match>().Where(x => x.State == EntityState.Added && x.Entity.RowVersion == null))
            {
                entry.Entity.RowVersion = [1, 2, 3, 4, 5, 6, 7, 8];
            }
        };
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

    private readonly Sport sport;
    private readonly Court court;
    private readonly Venue venue;

    /// <summary>Initializes a new instance of MatchServiceCreateTests.</summary>
    public MatchServiceCreateTests()
    {
        sport = TestData.NewSport("Football");
        court = TestData.NewCourt("Court 1", capacity: 10, sports: sport);
        venue = TestData.NewVenue(FirstChangeableDate.AddDays(2));
    }

    private MatchCreateRequestData ValidRequest() => new()
    {
        OrganiserId = Organiser.Id,
        SportId = sport.Id,
        CourtId = court.Id,
        VenueId = venue.Id,
        Title = "Friday football",
        Description = "Casual game",
        DurationMinutes = 60,
        MinPlayers = 4,
        MaxPlayers = 8,
        MinSkill = SkillLevel.Beginner,
        MaxSkill = SkillLevel.Intermediate,
        PricePerPlayer = 7.5m
    };

    /// <summary>Provides CreateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => matchService.CreateAsync(null!));
    }

    /// <summary>Provides CreateAsync InvalidFields AreRejectedBeforeAnythingIsLookedUp behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_InvalidFields_AreRejectedBeforeAnythingIsLookedUp()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.Title = " x ";
        request.SportId = Guid.NewGuid(); // would be a second problem if validation did not come first

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsInvalidInput(response);
        Assert.AreEqual(0, await dbContext.Matches.CountAsync());
    }

    /// <summary>Provides CreateAsync UnknownSport IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_UnknownSport_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.SportId = Guid.NewGuid();

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, nameof(request.SportId));
    }

    /// <summary>Provides CreateAsync UnknownCourt IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_UnknownCourt_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.CourtId = Guid.NewGuid();

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, MatchMessages.InvalidCourt, nameof(request.CourtId));
    }

    /// <summary>Provides CreateAsync CourtThatDoesNotHostTheSport IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_CourtThatDoesNotHostTheSport_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var tennis = TestData.NewSport("Tennis");
        dbContext.AddRange(tennis);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.SportId = tennis.Id;

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, MatchMessages.CourtSportMismatch, nameof(request.CourtId));
    }

    /// <summary>Provides CreateAsync MoreThanTheCourtCapacity IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_MoreThanTheCourtCapacity_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.MaxPlayers = court.Capacity + 1;

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsInvalid(
            response, string.Format(MatchMessages.CourtCapacityFormat, court.Capacity), nameof(request.MaxPlayers));
    }

    /// <summary>Provides CreateAsync UnknownOrDeletedSlot IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_UnknownOrDeletedSlot_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var deleted = TestData.NewVenue(FirstChangeableDate.AddDays(3), isDeleted: true);
        dbContext.AddRange(deleted);
        dbContext.SaveChanges();

        var unknown = ValidRequest();
        unknown.VenueId = Guid.NewGuid();
        var deletedRequest = ValidRequest();
        deletedRequest.VenueId = deleted.Id;

        ResponseAssert.IsInvalid(await matchService.CreateAsync(unknown), MatchMessages.InvalidSlot, nameof(unknown.VenueId));
        ResponseAssert.IsInvalid(await matchService.CreateAsync(deletedRequest), MatchMessages.InvalidSlot);
    }

    /// <summary>Provides CreateAsync SlotAlreadyBookedByAMatch IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_SlotAlreadyBookedByAMatch_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var taken = AddMatch(dbContext, FirstChangeableDate.AddDays(4));
        var request = ValidRequest();
        request.VenueId = taken.Event!.VenueId;

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, MatchMessages.SlotTaken, nameof(request.VenueId));
    }

    /// <summary>Provides CreateAsync SlotTooCloseOrInThePast IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_SlotTooCloseOrInThePast_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var close = TestData.NewVenue(FirstChangeableDate.AddDays(-1));
        var past = TestData.NewVenue(TestData.Today.AddDays(-5));
        dbContext.AddRange(close);
        dbContext.SaveChanges();
        dbContext.AddRange(past);
        dbContext.SaveChanges();

        foreach (var slot in new[] { close, past })
        {
            var request = ValidRequest();
            request.VenueId = slot.Id;

            var response = await matchService.CreateAsync(request);

            ResponseAssert.IsInvalid(response, MatchMessages.SlotTooCloseOrPast, nameof(request.VenueId));
        }

        Assert.AreEqual(0, await dbContext.Matches.CountAsync());
    }

    /// <summary>Provides CreateAsync FirstAllowedDay IsAccepted behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_FirstAllowedDay_IsAccepted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var firstDay = TestData.NewVenue(FirstChangeableDate);
        dbContext.AddRange(firstDay);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.VenueId = firstDay.Id;

        ResponseAssert.IsSuccess(await matchService.CreateAsync(request));
    }

    /// <summary>Provides CreateAsync ValidRequest CreatesTheMatchBookedOnTheSlot behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_ValidRequest_CreatesTheMatchBookedOnTheSlot()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var request = ValidRequest();
        request.Title = "  Friday football  ";

        var response = await matchService.CreateAsync(request);

        ResponseAssert.IsSuccess(response);
        var match = await dbContext.Matches.Include(x => x.Event).Include(x => x.Participants).SingleAsync();
        Assert.AreEqual(match.Id, response.ResponseData);
        Assert.AreEqual(Organiser.Id, match.OrganiserId);
        Assert.AreEqual("Friday football", match.Title);
        Assert.AreEqual("Casual game", match.Description);
        Assert.AreEqual(60, match.DurationMinutes);
        Assert.AreEqual(4, match.MinPlayers);
        Assert.AreEqual(8, match.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, match.MinSkill);
        Assert.AreEqual(SkillLevel.Intermediate, match.MaxSkill);
        Assert.AreEqual(7.5m, match.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Open, match.Status);
        Assert.IsFalse(match.IsDeleted);
        Assert.AreEqual(sport.Id, match.Event!.SportId);
        Assert.AreEqual(court.Id, match.Event.CourtId);
        Assert.AreEqual(venue.Id, match.Event.VenueId);

    }

    /// <summary>Provides CreateAsync TheOrganiserJoinsTheirOwnMatch behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_TheOrganiserJoinsTheirOwnMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        var response = await matchService.CreateAsync(ValidRequest());

        ResponseAssert.IsSuccess(response);
        var participant = await dbContext.MatchParticipants.SingleAsync();
        Assert.AreEqual(Organiser.Id, participant.UserId);
        Assert.AreEqual(ParticipantStatus.Joined, participant.Status);
        Assert.AreEqual(TestData.Now, participant.JoinedOn);
        Assert.AreEqual(TestData.Now, participant.StatusChangedOn);
        Assert.IsFalse(participant.IsLateCancel);
    }

    /// <summary>Provides CreateAsync WhenTheSlotIsTakenInTheMeantime ReturnsAConflictAndSavesNothing behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_WhenTheSlotIsTakenInTheMeantime_ReturnsAConflictAndSavesNothing()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.AddRange(Organiser, sport, court, venue);
        dbContext.SaveChanges();
        await dbContext.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectMatchInsert BEFORE INSERT ON Matches BEGIN SELECT RAISE(ABORT, 'Duplicate key.'); END;");

        var response = await matchService.CreateAsync(ValidRequest());

        ResponseAssert.IsConflict(response, MatchMessages.SlotJustTaken);
        Assert.AreEqual(0, await dbContext.Matches.CountAsync());
    }
}
