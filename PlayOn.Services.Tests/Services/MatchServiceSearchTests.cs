using PlayOn.Services.Contracts;
using PlayOn.Data;
using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using System.Globalization;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Match.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for MatchServiceSearchTests.</summary>
[TestClass]
public sealed class MatchServiceSearchTests : PlayOnServiceTest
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

    private async Task<List<Guid>> SearchIdsAsync(IMatchService matchService, MatchSearchRequestData? search = null, PageRequestData? page = null)
    {
        var response = await matchService.GetSinglePageAsync(search ?? new MatchSearchRequestData(), page ?? new PageRequestData());
        ResponseAssert.IsSuccess(response);
        return response.ResponseData.PageItems.Select(x => x.Id).ToList();
    }

    // ---------------- validation ----------------

    /// <summary>Verifies GetSinglePageAsync InvalidSearch IsRejected behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_InvalidSearch_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var service = matchService;

        var longTerm = await service.GetSinglePageAsync(
            new MatchSearchRequestData { SearchTerm = new string('a', MatchRules.SearchTermMaxLength + 1) }, new PageRequestData());
        var longCity = await service.GetSinglePageAsync(
            new MatchSearchRequestData { City = new string('a', MatchRules.CityMaxLength + 1) }, new PageRequestData());
        var badSkill = await service.GetSinglePageAsync(
            new MatchSearchRequestData { Skill = (SkillLevel)99 }, new PageRequestData());
        var badSort = await service.GetSinglePageAsync(
            new MatchSearchRequestData { Sort = (MatchSort)99 }, new PageRequestData());

        ResponseAssert.IsInvalidInput(longTerm);
        ResponseAssert.IsInvalidInput(longCity);
        ResponseAssert.IsInvalidInput(badSkill);
        ResponseAssert.IsInvalidInput(badSort);
    }

    /// <summary>Verifies GetSinglePageAsync UnknownSport IsRejected behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_UnknownSport_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await matchService.GetSinglePageAsync(
            new MatchSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, nameof(MatchSearchRequestData.SportId));
    }

    // ---------------- base filters and dates ----------------

    /// <summary>Verifies GetSinglePageAsync NoMatches ReturnsAnEmptyPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NoMatches_ReturnsAnEmptyPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await matchService.GetSinglePageAsync(new MatchSearchRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
    }

    /// <summary>Verifies GetSinglePageAsync ShowsOnlyOpenAndConfirmedMatchesOfActiveVenues behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ShowsOnlyOpenAndConfirmedMatchesOfActiveVenues()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var open = AddMatch(dbContext, status: MatchStatus.Open);
        var confirmed = AddMatch(dbContext, status: MatchStatus.Confirmed);
        AddMatch(dbContext, status: MatchStatus.Cancelled);
        AddMatch(dbContext, status: MatchStatus.Completed);
        AddMatch(dbContext, matchDeleted: true);
        AddMatch(dbContext, venueDeleted: true);
        AddEventlessMatch(dbContext, Organiser, "No event");
        dbContext.SaveChanges();

        CollectionAssert.AreEquivalent(new[] { open.Id, confirmed.Id }, await SearchIdsAsync(matchService));
    }

    /// <summary>Verifies GetSinglePageAsync ByDefault IncludesMatchesFromToday behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ByDefault_IncludesMatchesFromToday()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var today = AddMatch(dbContext, TestData.Today);
        AddMatch(dbContext, TestData.Today.AddDays(-1));

        CollectionAssert.AreEqual(new[] { today.Id }, await SearchIdsAsync(matchService));
    }

    /// <summary>Verifies GetSinglePageAsync From FiltersByDate behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_From_FiltersByDate()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var past = AddMatch(dbContext, TestData.Today.AddDays(-2));
        var soon = AddMatch(dbContext, TestData.Today.AddDays(3));
        var later = AddMatch(dbContext, TestData.Today.AddDays(12));

        CollectionAssert.AreEqual(
            new[] { later.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { From = TestData.Today.AddDays(12) }));
        CollectionAssert.AreEqual(
            new[] { past.Id, soon.Id, later.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { From = TestData.Today.AddDays(-2) }));
    }

    // ---------------- filters ----------------

    /// <summary>Verifies GetSinglePageAsync SportFilter ReturnsOnlyThatSport behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_SportFilter_ReturnsOnlyThatSport()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var football = TestData.NewSport("Football");
        var footballMatch = AddMatch(dbContext, sport: football);
        AddMatch(dbContext, sport: TestData.NewSport("Tennis"));

        CollectionAssert.AreEqual(
            new[] { footballMatch.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { SportId = football.Id }));
    }

    /// <summary>Verifies GetSinglePageAsync CityFilter MatchesWhenEitherNameContainsTheOther behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_CityFilter_MatchesWhenEitherNameContainsTheOther()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var sofia = AddMatch(dbContext, city: "Sofia");
        AddMatch(dbContext, city: "Plovdiv");

        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(matchService, new MatchSearchRequestData { City = " Sof " }));
        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(matchService, new MatchSearchRequestData { City = "Sofia region" }));
        CollectionAssert.AreEqual(Array.Empty<Guid>(), await SearchIdsAsync(matchService, new MatchSearchRequestData { City = "Varna" }));
    }

    /// <summary>Verifies GetSinglePageAsync SearchTerm MatchesTitleVenueOrSport behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_SearchTerm_MatchesTitleVenueOrSport()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var byTitle = AddMatch(dbContext, title: "Thursday Derby");
        var byVenue = AddMatch(dbContext, venueName: "Derby Park");
        var bySport = AddMatch(dbContext, sport: TestData.NewSport("Derbyball"));
        AddMatch(dbContext, title: "Something else");

        CollectionAssert.AreEquivalent(
            new[] { byTitle.Id, byVenue.Id, bySport.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { SearchTerm = "  Derby " }));
    }

    /// <summary>Verifies GetSinglePageAsync BlankSearchTermAndCity AreIgnored behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_BlankSearchTermAndCity_AreIgnored()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddMatch(dbContext);

        CollectionAssert.AreEqual(
            new[] { match.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { SearchTerm = "  ", City = "  " }));
    }

    /// <summary>Verifies GetSinglePageAsync SkillFilter ReturnsMatchesWhoseRangeContainsTheSkill behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_SkillFilter_ReturnsMatchesWhoseRangeContainsTheSkill()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var beginners = AddMatch(dbContext, minSkill: SkillLevel.Beginner, maxSkill: SkillLevel.Beginner);
        var intermediate = AddMatch(dbContext, minSkill: SkillLevel.Beginner, maxSkill: SkillLevel.Intermediate);
        var advanced = AddMatch(dbContext, minSkill: SkillLevel.Intermediate, maxSkill: SkillLevel.Advanced);

        CollectionAssert.AreEquivalent(
            new[] { beginners.Id, intermediate.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { Skill = SkillLevel.Beginner }));
        CollectionAssert.AreEquivalent(
            new[] { intermediate.Id, advanced.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { Skill = SkillLevel.Intermediate }));
        CollectionAssert.AreEquivalent(
            new[] { advanced.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { Skill = SkillLevel.Advanced }));
    }

    /// <summary>Verifies GetSinglePageAsync OnlyWithFreeSpots HidesFullMatches behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_OnlyWithFreeSpots_HidesFullMatches()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var full = AddMatch(dbContext, maxPlayers: 2);
        AddParticipants(dbContext, full, ParticipantStatus.Joined, 2);
        var withSpot = AddMatch(dbContext, maxPlayers: 2);
        AddParticipants(dbContext, withSpot, ParticipantStatus.Joined, 1);
        var waitlistOnly = AddMatch(dbContext, maxPlayers: 2);
        AddParticipants(dbContext, waitlistOnly, ParticipantStatus.Waitlisted, 3); // waitlisted players do not take a spot

        CollectionAssert.AreEquivalent(
            new[] { withSpot.Id, waitlistOnly.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { OnlyWithFreeSpots = true }));
        CollectionAssert.AreEquivalent(
            new[] { full.Id, withSpot.Id, waitlistOnly.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { OnlyWithFreeSpots = false }));
    }

    // ---------------- sorting ----------------

    /// <summary>Verifies GetSinglePageAsync DefaultSort IsSoonestFirst behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_DefaultSort_IsSoonestFirst()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var later = AddMatch(dbContext, TestData.Today.AddDays(6), new TimeOnly(10, 0));
        var tennis = AddMatch(dbContext, TestData.Today.AddDays(3), new TimeOnly(18, 0), sport: TestData.NewSport("Tennis"));
        var football = AddMatch(dbContext, TestData.Today.AddDays(3), new TimeOnly(18, 0), sport: TestData.NewSport("Football"));
        var morning = AddMatch(dbContext, TestData.Today.AddDays(3), new TimeOnly(9, 0));

        CollectionAssert.AreEqual(
            new[] { morning.Id, football.Id, tennis.Id, later.Id },
            await SearchIdsAsync(matchService));
    }

    /// <summary>Verifies GetSinglePageAsync CheapestSort OrdersByPriceThenDate behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_CheapestSort_OrdersByPriceThenDate()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            await using var scope = ServiceProvider.CreateAsyncScope();
            var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
            var expensive = AddMatch(dbContext, TestData.Today.AddDays(1), pricePerPlayer: 30m);
            var cheapLater = AddMatch(dbContext, TestData.Today.AddDays(5), pricePerPlayer: 5m);
            var cheapSooner = AddMatch(dbContext, TestData.Today.AddDays(2), pricePerPlayer: 5m);
            var free = AddMatch(dbContext, TestData.Today.AddDays(9), pricePerPlayer: 0m);

            CollectionAssert.AreEqual(
                new[] { free.Id, cheapSooner.Id, cheapLater.Id, expensive.Id },
                await SearchIdsAsync(matchService, new MatchSearchRequestData { Sort = MatchSort.Cheapest }));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    /// <summary>Verifies GetSinglePageAsync MostSpotsSort OrdersByFreeSpots behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MostSpotsSort_OrdersByFreeSpots()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var nearlyFull = AddMatch(dbContext, TestData.Today.AddDays(1), maxPlayers: 4);
        AddParticipants(dbContext, nearlyFull, ParticipantStatus.Joined, 3);   // 1 free
        var empty = AddMatch(dbContext, TestData.Today.AddDays(5), maxPlayers: 6); // 6 free
        var half = AddMatch(dbContext, TestData.Today.AddDays(2), maxPlayers: 6);
        AddParticipants(dbContext, half, ParticipantStatus.Joined, 3);         // 3 free

        CollectionAssert.AreEqual(
            new[] { empty.Id, half.Id, nearlyFull.Id },
            await SearchIdsAsync(matchService, new MatchSearchRequestData { Sort = MatchSort.MostSpots }));
    }

    // ---------------- mapping and paging ----------------

    /// <summary>Verifies GetSinglePageAsync MapsTheMatchCard behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheMatchCard()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle);
        var match = AddMatch(dbContext,
            TestData.Today.AddDays(4), new TimeOnly(19, 30), MatchStatus.Confirmed, sport: sport,
            title: "Padel night", city: "Varna", venueName: "Padel Club", maxPlayers: 6,
            minSkill: SkillLevel.Intermediate, durationMinutes: 90, pricePerPlayer: 12.5m);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 2);
        AddParticipants(dbContext, match, ParticipantStatus.Waitlisted, 1);
        AddParticipants(dbContext, match, ParticipantStatus.Cancelled, 1);

        var response = await matchService.GetSinglePageAsync(new MatchSearchRequestData(), new PageRequestData());

        var card = response.ResponseData.PageItems.Single();
        Assert.AreEqual(match.Id, card.Id);
        Assert.AreEqual("Padel night", card.Title);
        Assert.AreEqual("Padel", card.SportName);
        Assert.AreEqual(SportIcon.TableTennisPaddle, card.SportIcon);
        Assert.AreEqual("Padel Club", card.VenueName);
        Assert.AreEqual("Varna", card.City);
        Assert.AreEqual(TestData.Today.AddDays(4), card.Date);
        Assert.AreEqual(new TimeOnly(19, 30), card.StartsAt);
        Assert.AreEqual(90, card.DurationMinutes);
        Assert.AreEqual(2, card.Joined);
        Assert.AreEqual(6, card.MaxPlayers);
        Assert.AreEqual(1, card.Waitlisted);
        Assert.AreEqual(SkillLevel.Intermediate, card.MinSkill);
        Assert.AreEqual(12.5m, card.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, card.Status);
    }

    /// <summary>Verifies GetSinglePageAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var matches = Enumerable.Range(1, 5).Select(i => AddMatch(dbContext, TestData.Today.AddDays(i))).ToList();

        var response = await matchService.GetSinglePageAsync(
            new MatchSearchRequestData(), new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { matches[2].Id, matches[3].Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------------- main response model ----------------

    /// <summary>Verifies GetMainResponseModelAsync InvalidSearch ReturnsTheErrors behavior.</summary>
    [TestMethod]
    public async Task GetMainResponseModelAsync_InvalidSearch_ReturnsTheErrors()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await matchService.GetMainResponseModelAsync(
            new MatchSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport);
    }

    /// <summary>Verifies GetMainResponseModelAsync CombinesThePageWithTheOptions behavior.</summary>
    [TestMethod]
    public async Task GetMainResponseModelAsync_CombinesThePageWithTheOptions()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, matchService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport("Football");
        var match = AddMatch(dbContext, sport: sport);
        var freeVenue = TestData.NewVenue(TestData.Today.AddDays(20));
        dbContext.AddRange(freeVenue);
        dbContext.SaveChanges();

        var response = await matchService.GetMainResponseModelAsync(new MatchSearchRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData.Page.PageItems.Single().Id);
        Assert.AreEqual(1, response.ResponseData.Options.SportOptions.Count);
        Assert.AreEqual(1, response.ResponseData.Options.CourtOptions.Count);
        Assert.AreEqual(freeVenue.Id, response.ResponseData.Options.VenueOptions.Single().Id);
    }
}
