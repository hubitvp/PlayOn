using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Home.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for HomeServiceTests.</summary>
[TestClass]
public sealed class HomeServiceTests : PlayOnServiceTest
{
    private static async Task<(PlayOnDbContext DbContext, IHomeService HomeService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();

        var homeService = serviceProvider.GetRequiredService<IHomeService>();
        return (dbContext, homeService);
    }

    private Match AddMatch(
        PlayOnDbContext context,
        DateOnly? date = null,
        Sport? sport = null,
        string city = "Sofia",
        MatchStatus status = MatchStatus.Open,
        bool matchDeleted = false,
        bool venueDeleted = false,
        TimeOnly? startsAt = null,
        string? venueName = null,
        string? title = null)
    {
        sport ??= TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date ?? TestData.Today.AddDays(5), startsAt, venueName, city, isDeleted: venueDeleted);
        var match = TestData.NewMatch(TestData.NewUser(), sport, court, venue, title: title, status: status, isDeleted: matchDeleted);

        context.Matches.Add(match);
        context.SaveChanges();
        return match;
    }

    private async Task<List<Guid>> SearchIdsAsync(
        IHomeService homeService,
        HomeSearchRequestData? search = null)
    {
        var response = await homeService.GetSinglePageAsync(search ?? new HomeSearchRequestData(), new PageRequestData());
        ResponseAssert.IsSuccess(response);
        return response.ResponseData.PageItems.Select(x => x.Id).ToList();
    }

    // ---------------- base filters ----------------

    /// <summary>Verifies GetSinglePageAsync NoMatches ReturnsAnEmptyPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NoMatches_ReturnsAnEmptyPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await homeService.GetSinglePageAsync(new HomeSearchRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        Assert.AreEqual(1, response.ResponseData.PageInfo.TotalPages);
    }

    /// <summary>Verifies GetSinglePageAsync ShowsOnlyOpenAndConfirmedMatchesThatAreNotDeleted behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ShowsOnlyOpenAndConfirmedMatchesThatAreNotDeleted()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);

        var open = AddMatch(context: dbContext, status: MatchStatus.Open);
        var confirmed = AddMatch(context: dbContext, status: MatchStatus.Confirmed);
        AddMatch(context: dbContext, status: MatchStatus.Cancelled);
        AddMatch(context: dbContext, status: MatchStatus.Completed);
        AddMatch(context: dbContext, matchDeleted: true);
        AddMatch(context: dbContext, venueDeleted: true);

        dbContext.Matches.Add(new Match
        {
            Id = Guid.NewGuid(),
            OrganiserId = open.OrganiserId,
            Organiser = open.Organiser,
            Title = "No event",
            DurationMinutes = 60,
            MinPlayers = 2,
            MaxPlayers = 4,
            PricePerPlayer = 10m,
            Status = MatchStatus.Open,
            IsDeleted = false,
            Event = null,
            RowVersion = new byte[8]
        });
        await dbContext.SaveChangesAsync();

        var ids = await SearchIdsAsync(homeService);

        CollectionAssert.AreEquivalent(new[] { open.Id, confirmed.Id }, ids);
    }

    // ---------------- date filter ----------------

    /// <summary>Verifies GetSinglePageAsync ByDefault StartsTomorrow behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ByDefault_StartsTomorrow()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);

        var today = AddMatch(dbContext, TestData.Today);
        var tomorrow = AddMatch(dbContext, TestData.Today.AddDays(HomeSearchRules.EarliestStartOffsetDays));

        var ids = await SearchIdsAsync(homeService);

        CollectionAssert.AreEqual(new[] { tomorrow.Id }, ids);
        Assert.IsFalse(ids.Contains(today.Id));
    }

    /// <summary>Verifies GetSinglePageAsync UsesTheDateOfTheClock behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_UsesTheDateOfTheClock()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext, TestData.Today.AddDays(1));

        var clock = scope.ServiceProvider.GetRequiredService<TestTimeProvider>();
        clock.Advance(TimeSpan.FromDays(1));

        CollectionAssert.AreEqual(Array.Empty<Guid>(), await SearchIdsAsync(homeService));
    }

    /// <summary>Verifies GetSinglePageAsync FromInTheFuture HidesEarlierMatches behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_FromInTheFuture_HidesEarlierMatches()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext, TestData.Today.AddDays(2));
        var included = AddMatch(dbContext, TestData.Today.AddDays(10));

        var ids = await SearchIdsAsync(homeService, new HomeSearchRequestData { From = TestData.Today.AddDays(10) });

        CollectionAssert.AreEqual(new[] { included.Id }, ids);
    }

    /// <summary>Verifies GetSinglePageAsync FromTodayOrInThePast IsTreatedAsTomorrow behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_FromTodayOrInThePast_IsTreatedAsTomorrow()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext, TestData.Today);
        var tomorrow = AddMatch(dbContext, TestData.Today.AddDays(1));

        var fromPast = await SearchIdsAsync(homeService, new HomeSearchRequestData { From = TestData.Today.AddDays(-30) });
        var fromToday = await SearchIdsAsync(homeService, new HomeSearchRequestData { From = TestData.Today });

        CollectionAssert.AreEqual(new[] { tomorrow.Id }, fromPast);
        CollectionAssert.AreEqual(new[] { tomorrow.Id }, fromToday);
    }

    // ---------------- sport filter ----------------

    /// <summary>Verifies GetSinglePageAsync SportFilter ReturnsOnlyMatchesOfThatSport behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_SportFilter_ReturnsOnlyMatchesOfThatSport()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var football = TestData.NewSport("Football");
        var tennis = TestData.NewSport("Tennis");
        var footballMatch = AddMatch(dbContext, sport: football);
        AddMatch(dbContext, sport: tennis);

        var ids = await SearchIdsAsync(homeService, new HomeSearchRequestData { SportId = football.Id });

        CollectionAssert.AreEqual(new[] { footballMatch.Id }, ids);
    }

    /// <summary>Verifies GetSinglePageAsync UnknownSport IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_UnknownSport_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext);

        var response = await homeService.GetSinglePageAsync(
            new HomeSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, nameof(HomeSearchRequestData.SportId));
    }

    // ---------------- city filter ----------------

    /// <summary>Verifies GetSinglePageAsync CityFilter MatchesWhenEitherNameContainsTheOther behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_CityFilter_MatchesWhenEitherNameContainsTheOther()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var sofia = AddMatch(dbContext, city: "Sofia");
        var plovdiv = AddMatch(dbContext, city: "Plovdiv");

        // The search is part of the venue city ...
        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(homeService, new HomeSearchRequestData { City = "Sof" }));
        // ... or the venue city is part of the search.
        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(homeService, new HomeSearchRequestData { City = "Sofia region" }));
        CollectionAssert.AreEqual(new[] { plovdiv.Id }, await SearchIdsAsync(homeService, new HomeSearchRequestData { City = "Plovdiv" }));
        CollectionAssert.AreEqual(Array.Empty<Guid>(), await SearchIdsAsync(homeService, new HomeSearchRequestData { City = "Varna" }));
    }

    /// <summary>Verifies GetSinglePageAsync CityFilter TrimsTheTerm AndIgnoresWhitespace behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_CityFilter_TrimsTheTerm_AndIgnoresWhitespace()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var sofia = AddMatch(dbContext, city: "Sofia");
        var plovdiv = AddMatch(dbContext, city: "Plovdiv");

        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(homeService, new HomeSearchRequestData { City = "   Sofia  " }));
        CollectionAssert.AreEquivalent(
            new[] { sofia.Id, plovdiv.Id },
            await SearchIdsAsync(homeService, new HomeSearchRequestData { City = "   " }));
    }

    // ---------------- ordering, mapping, paging ----------------

    /// <summary>Verifies GetSinglePageAsync OrdersByDateTimeSportAndVenue behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_OrdersByDateTimeSportAndVenue()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var tennis = TestData.NewSport("Tennis");
        var later = AddMatch(dbContext, TestData.Today.AddDays(6), startsAt: new TimeOnly(10, 0));
        var tennisB = AddMatch(dbContext, TestData.Today.AddDays(3), sport: tennis, startsAt: new TimeOnly(18, 0), venueName: "B hall");
        var tennisA = AddMatch(dbContext, TestData.Today.AddDays(3), sport: tennis, startsAt: new TimeOnly(18, 0), venueName: "A hall");
        var football = AddMatch(dbContext, TestData.Today.AddDays(3), sport: TestData.NewSport("Football"), startsAt: new TimeOnly(18, 0));
        var morning = AddMatch(dbContext, TestData.Today.AddDays(3), startsAt: new TimeOnly(9, 0));

        var ids = await SearchIdsAsync(homeService);

        CollectionAssert.AreEqual(new[] { morning.Id, football.Id, tennisA.Id, tennisB.Id, later.Id }, ids);
    }

    /// <summary>Verifies GetSinglePageAsync MapsTheMatchCard behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheMatchCard()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle);
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(TestData.Today.AddDays(4), new TimeOnly(19, 30), "Padel Club", "Varna");
        var match = TestData.NewMatch(
            TestData.NewUser(), sport, court, venue, title: "Padel night", status: MatchStatus.Confirmed,
            maxPlayers: 6, minSkill: SkillLevel.Intermediate, durationMinutes: 90, pricePerPlayer: 12.5m);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Joined);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Joined);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Cancelled);
        dbContext.Matches.Add(match);
        await dbContext.SaveChangesAsync();

        var response = await homeService.GetSinglePageAsync(new HomeSearchRequestData(), new PageRequestData());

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
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var matches = Enumerable.Range(2, 5).Select(i => AddMatch(dbContext, TestData.Today.AddDays(i))).ToList();

        var response = await homeService.GetSinglePageAsync(
            new HomeSearchRequestData(), new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { matches[2].Id, matches[3].Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------------- sport options and the home model ----------------

    /// <summary>Verifies GetSportOptionsAsync ReturnsTheSportsOrderedByName behavior.</summary>
    [TestMethod]
    public async Task GetSportOptionsAsync_ReturnsTheSportsOrderedByName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Sports.AddRange(TestData.NewSport("Tennis"), TestData.NewSport("Basketball"));
        await dbContext.SaveChangesAsync();

        var response = await homeService.GetSportOptionsAsync();

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(new[] { "Basketball", "Tennis" }, response.ResponseData.Select(x => x.Name).ToList());
    }

    /// <summary>Verifies GetMainResponseModelAsync CombinesThePageAndTheSportOptions behavior.</summary>
    [TestMethod]
    public async Task GetMainResponseModelAsync_CombinesThePageAndTheSportOptions()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var football = TestData.NewSport("Football");
        var match = AddMatch(dbContext, sport: football);
        dbContext.Sports.Add(TestData.NewSport("Aikido"));
        await dbContext.SaveChangesAsync();

        var response = await homeService.GetMainResponseModelAsync(new HomeSearchRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData.Page.PageItems.Single().Id);
        CollectionAssert.AreEqual(
            new[] { "Aikido", "Football" },
            response.ResponseData.SportOptions.Select(x => x.Name).ToList());
    }

    /// <summary>Verifies GetMainResponseModelAsync WhenTheSearchIsInvalid ReturnsTheErrors behavior.</summary>
    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenTheSearchIsInvalid_ReturnsTheErrors()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (_, homeService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await homeService.GetMainResponseModelAsync(
            new HomeSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, nameof(HomeSearchRequestData.SportId));
    }
}
