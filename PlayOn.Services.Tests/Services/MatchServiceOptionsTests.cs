using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Data;
using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for MatchServiceOptionsTests.</summary>
[TestClass]
public sealed class MatchServiceOptionsTests : PlayOnServiceTest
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

    /// <summary>Verifies GetSportOptionsAsync ReturnsTheSportsOrderedByName behavior.</summary>
    [TestMethod]
    public async Task GetSportOptionsAsync_ReturnsTheSportsOrderedByName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var tennis = TestData.NewSport("Tennis");
        var basketball = TestData.NewSport("Basketball");
        dbContext.AddRange(tennis, basketball);
        dbContext.SaveChanges();

        var response = await matchService.GetSportOptionsAsync();

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(new[] { "Basketball", "Tennis" }, response.ResponseData.Select(x => x.Name).ToList());
        Assert.AreEqual(basketball.Id, response.ResponseData[0].Id);
    }

    /// <summary>Verifies GetCourtOptionsAsync ReturnsTheCourtsWithTheirSports behavior.</summary>
    [TestMethod]
    public async Task GetCourtOptionsAsync_ReturnsTheCourtsWithTheirSports()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var football = TestData.NewSport("Football");
        var tennis = TestData.NewSport("Tennis");
        var zeta = TestData.NewCourt("Zeta", 30, surface: Surface.Clay, sports: [football, tennis]);
        var alpha = TestData.NewCourt("Alpha", 10, surface: Surface.Sand, sports: [football]);
        dbContext.AddRange(zeta, alpha);
        dbContext.SaveChanges();

        var response = await matchService.GetCourtOptionsAsync();

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(2, response.ResponseData.Count);
        var first = response.ResponseData[0];
        Assert.AreEqual(alpha.Id, first.CourtId);
        Assert.AreEqual("Alpha", first.Name);
        Assert.AreEqual(Surface.Sand, first.Surface);
        Assert.AreEqual(10, first.Capacity);
        CollectionAssert.AreEquivalent(new[] { football.Id }, first.SportIds.ToList());
        CollectionAssert.AreEquivalent(new[] { football.Id, tennis.Id }, response.ResponseData[1].SportIds.ToList());
    }

    /// <summary>Verifies GetVenueOptionsAsync ReturnsOnlyFreeVenuesFarEnoughAhead behavior.</summary>
    [TestMethod]
    public async Task GetVenueOptionsAsync_ReturnsOnlyFreeVenuesFarEnoughAhead()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var free = TestData.NewVenue(FirstChangeableDate, name: "Free");
        var tooClose = TestData.NewVenue(FirstChangeableDate.AddDays(-1), name: "Too close");
        var deleted = TestData.NewVenue(FirstChangeableDate.AddDays(2), name: "Deleted", isDeleted: true);
        dbContext.AddRange(free, tooClose, deleted);
        dbContext.SaveChanges();
        AddMatch(dbContext, FirstChangeableDate.AddDays(3)); // a booked venue

        var response = await matchService.GetVenueOptionsAsync(null);

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(new[] { free.Id }, response.ResponseData.Select(x => x.Id).ToList());
    }

    /// <summary>Verifies GetVenueOptionsAsync FromALaterDate HidesEarlierVenues behavior.</summary>
    [TestMethod]
    public async Task GetVenueOptionsAsync_FromALaterDate_HidesEarlierVenues()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var early = TestData.NewVenue(FirstChangeableDate.AddDays(1));
        var late = TestData.NewVenue(FirstChangeableDate.AddDays(10));
        dbContext.AddRange(early, late);
        dbContext.SaveChanges();

        var response = await matchService.GetVenueOptionsAsync(FirstChangeableDate.AddDays(10));

        CollectionAssert.AreEqual(new[] { late.Id }, response.ResponseData.Select(x => x.Id).ToList());
    }

    /// <summary>Verifies GetVenueOptionsAsync FromAnEarlierDate StillRespectsTheMinimumLeadTime behavior.</summary>
    [TestMethod]
    public async Task GetVenueOptionsAsync_FromAnEarlierDate_StillRespectsTheMinimumLeadTime()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var tooClose = TestData.NewVenue(FirstChangeableDate.AddDays(-1));
        var ok = TestData.NewVenue(FirstChangeableDate);
        dbContext.AddRange(tooClose, ok);
        dbContext.SaveChanges();

        var response = await matchService.GetVenueOptionsAsync(TestData.Today);

        CollectionAssert.AreEqual(new[] { ok.Id }, response.ResponseData.Select(x => x.Id).ToList());
    }

    /// <summary>Verifies GetVenueOptionsAsync OrdersByDateThenStartTimeAndMapsTheVenue behavior.</summary>
    [TestMethod]
    public async Task GetVenueOptionsAsync_OrdersByDateThenStartTimeAndMapsTheVenue()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var later = TestData.NewVenue(FirstChangeableDate.AddDays(2), new TimeOnly(10, 0));
        var evening = TestData.NewVenue(FirstChangeableDate.AddDays(1), new TimeOnly(20, 0), "Arena", "Varna");
        var morning = TestData.NewVenue(FirstChangeableDate.AddDays(1), new TimeOnly(9, 0));
        dbContext.AddRange(later, evening, morning);
        dbContext.SaveChanges();

        var response = await matchService.GetVenueOptionsAsync(null);

        CollectionAssert.AreEqual(
            new[] { morning.Id, evening.Id, later.Id },
            response.ResponseData.Select(x => x.Id).ToList());
        var option = response.ResponseData[1];
        Assert.AreEqual("Arena", option.Name);
        Assert.AreEqual("Varna", option.City);
        Assert.AreEqual(FirstChangeableDate.AddDays(1), option.Date);
        Assert.AreEqual(new TimeOnly(20, 0), option.StartsAt);
        Assert.AreEqual(evening.ClosesAt, option.ClosesAt);
    }

    /// <summary>Verifies GetOptionsAsync ReturnsSportsCourtsAndVenues behavior.</summary>
    [TestMethod]
    public async Task GetOptionsAsync_ReturnsSportsCourtsAndVenues()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(FirstChangeableDate.AddDays(1));
        dbContext.AddRange(sport, court, venue);
        dbContext.SaveChanges();

        var response = await matchService.GetOptionsAsync(null);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(sport.Id, response.ResponseData.SportOptions.Single().Id);
        Assert.AreEqual(court.Id, response.ResponseData.CourtOptions.Single().CourtId);
        Assert.AreEqual(venue.Id, response.ResponseData.VenueOptions.Single().Id);
    }
}
