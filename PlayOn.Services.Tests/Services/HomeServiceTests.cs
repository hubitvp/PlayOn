using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Data.RepositoryContract;
using PlayOn.Data.RepositoryImplementation;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Home.RequestData;
using PlayOn.Services.Tests.Builders;
using PlayOn.Services.Tests.Fakes;

namespace PlayOn.Services.Tests;

[TestClass]
public class HomeServiceTests
{
    private readonly InMemoryPlayOnDatabaseContext inMemoryContext = InMemoryPlayOnDatabaseContext.CreateAsync().GetAwaiter().GetResult();
    private readonly TestTimeProvider timeProvider = new TestTimeProvider();
    private readonly ApplicationUser organiser = TestData.NewUser("Organiser");

    private HomeService CreateService()
    {
        IRepository<Match> matchRepository = new Repository<Match>(inMemoryContext.Context);
        IRepository<Sport> sportRepository = new Repository<Sport>(inMemoryContext.Context);

        return new HomeService(matchRepository, sportRepository, timeProvider);
    }

    private Match AddMatch(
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
        var match = TestData.NewMatch(organiser, sport, court, venue, title: title, status: status, isDeleted: matchDeleted);

        return inMemoryContext.Context.Set<Match>().Add(match).Entity;
    }

    private async Task<List<Guid>> SearchIdsAsync(HomeSearchRequestData? search = null)
    {
        var response = await CreateService().GetSinglePageAsync(search ?? new HomeSearchRequestData(), new PageRequestData());
        ResponseAssert.IsSuccess(response);
        return response.ResponseData.PageItems.Select(x => x.Id).ToList();
    }

    // ---------------- base filters ----------------

    [TestMethod]
    public async Task GetSinglePageAsync_NoMatches_ReturnsAnEmptyPage()
    {
        var response = await CreateService().GetSinglePageAsync(new HomeSearchRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        Assert.AreEqual(1, response.ResponseData.PageInfo.TotalPages);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_ShowsOnlyOpenAndConfirmedMatchesThatAreNotDeleted()
    {
        var open = AddMatch(status: MatchStatus.Open);
        var confirmed = AddMatch(status: MatchStatus.Confirmed);
        AddMatch(status: MatchStatus.Cancelled);
        AddMatch(status: MatchStatus.Completed);
        AddMatch(matchDeleted: true);
        AddMatch(venueDeleted: true);
        inMemoryContext.Context.Set<Match>().Add(new Match
        {
            Id = Guid.NewGuid(),
            Title = "No event",
            Status = MatchStatus.Open,
            Event = null,
            RowVersion = [1, 2, 3, 4, 5, 6, 7, 8]
        });
        await inMemoryContext.SaveChangesAsync();

        var ids = await SearchIdsAsync();

        CollectionAssert.AreEquivalent(new[] { open.Id, confirmed.Id }, ids);
    }

    // ---------------- date filter ----------------

    [TestMethod]
    public async Task GetSinglePageAsync_ByDefault_StartsTomorrow()
    {
        var today = AddMatch(TestData.Today);
        var tomorrow = AddMatch(TestData.Today.AddDays(HomeSearchRules.EarliestStartOffsetDays));
        await inMemoryContext.SaveChangesAsync();

        var ids = await SearchIdsAsync();

        CollectionAssert.AreEqual(new[] { tomorrow.Id }, ids);
        Assert.IsFalse(ids.Contains(today.Id));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_UsesTheDateOfTheClock()
    {
        AddMatch(TestData.Today.AddDays(1));
        await inMemoryContext.SaveChangesAsync();

        timeProvider.Advance(TimeSpan.FromDays(1)); // "tomorrow" is now today, so it is too early

        CollectionAssert.AreEqual(Array.Empty<Guid>(), await SearchIdsAsync());
    }

    [TestMethod]
    public async Task GetSinglePageAsync_FromInTheFuture_HidesEarlierMatches()
    {
        AddMatch(TestData.Today.AddDays(2));
        var included = AddMatch(TestData.Today.AddDays(10));
        await inMemoryContext.SaveChangesAsync();

        var ids = await SearchIdsAsync(new HomeSearchRequestData { From = TestData.Today.AddDays(10) });

        CollectionAssert.AreEqual(new[] { included.Id }, ids);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_FromTodayOrInThePast_IsTreatedAsTomorrow()
    {
        AddMatch(TestData.Today);
        var tomorrow = AddMatch(TestData.Today.AddDays(1));
        await inMemoryContext.SaveChangesAsync();

        var fromPast = await SearchIdsAsync(new HomeSearchRequestData { From = TestData.Today.AddDays(-30) });
        var fromToday = await SearchIdsAsync(new HomeSearchRequestData { From = TestData.Today });

        CollectionAssert.AreEqual(new[] { tomorrow.Id }, fromPast);
        CollectionAssert.AreEqual(new[] { tomorrow.Id }, fromToday);
    }

    // ---------------- sport filter ----------------

    [TestMethod]
    public async Task GetSinglePageAsync_SportFilter_ReturnsOnlyMatchesOfThatSport()
    {
        var football = TestData.NewSport("Football");
        var tennis = TestData.NewSport("Tennis");
        var footballMatch = AddMatch(sport: football);
        AddMatch(sport: tennis);
        await inMemoryContext.SaveChangesAsync();

        var ids = await SearchIdsAsync(new HomeSearchRequestData { SportId = football.Id });

        CollectionAssert.AreEqual(new[] { footballMatch.Id }, ids);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_UnknownSport_IsInvalid()
    {
        AddMatch();
        await inMemoryContext.SaveChangesAsync();

        var response = await CreateService().GetSinglePageAsync(
            new HomeSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, nameof(HomeSearchRequestData.SportId));
    }

    // ---------------- city filter ----------------

    [TestMethod]
    public async Task GetSinglePageAsync_CityFilter_MatchesWhenEitherNameContainsTheOther()
    {
        var sofia = AddMatch(city: "Sofia");
        var plovdiv = AddMatch(city: "Plovdiv");
        await inMemoryContext.SaveChangesAsync();

        // The search is part of the venue city ...
        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(new HomeSearchRequestData { City = "Sof" }));
        // ... or the venue city is part of the search.
        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(new HomeSearchRequestData { City = "Sofia region" }));
        CollectionAssert.AreEqual(new[] { plovdiv.Id }, await SearchIdsAsync(new HomeSearchRequestData { City = "Plovdiv" }));
        CollectionAssert.AreEqual(Array.Empty<Guid>(), await SearchIdsAsync(new HomeSearchRequestData { City = "Varna" }));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_CityFilter_TrimsTheTerm_AndIgnoresWhitespace()
    {
        var sofia = AddMatch(city: "Sofia");
        var plovdiv = AddMatch(city: "Plovdiv");
        await inMemoryContext.SaveChangesAsync();

        CollectionAssert.AreEqual(new[] { sofia.Id }, await SearchIdsAsync(new HomeSearchRequestData { City = "   Sofia  " }));
        CollectionAssert.AreEquivalent(
            new[] { sofia.Id, plovdiv.Id },
            await SearchIdsAsync(new HomeSearchRequestData { City = "   " }));
    }

    // ---------------- ordering, mapping, paging ----------------

    [TestMethod]
    public async Task GetSinglePageAsync_OrdersByDateTimeSportAndVenue()
    {
        var later = AddMatch(TestData.Today.AddDays(6), startsAt: new TimeOnly(10, 0));
        var tennisB = AddMatch(TestData.Today.AddDays(3), sport: TestData.NewSport("Tennis"), startsAt: new TimeOnly(18, 0), venueName: "B hall");
        var tennisA = AddMatch(TestData.Today.AddDays(3), sport: TestData.NewSport("Tennis"), startsAt: new TimeOnly(18, 0), venueName: "A hall");
        var football = AddMatch(TestData.Today.AddDays(3), sport: TestData.NewSport("Football"), startsAt: new TimeOnly(18, 0));
        var morning = AddMatch(TestData.Today.AddDays(3), startsAt: new TimeOnly(9, 0));
        await inMemoryContext.SaveChangesAsync();

        var ids = await SearchIdsAsync();

        CollectionAssert.AreEqual(new[] { morning.Id, football.Id, tennisA.Id, tennisB.Id, later.Id }, ids);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheMatchCard()
    {
        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle);
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(TestData.Today.AddDays(4), new TimeOnly(19, 30), "Padel Club", "Varna");
        var match = TestData.NewMatch(
            organiser, sport, court, venue, title: "Padel night", status: MatchStatus.Confirmed,
            maxPlayers: 6, minSkill: SkillLevel.Intermediate, durationMinutes: 90, pricePerPlayer: 12.5m);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Joined);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Joined);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted);
        TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Cancelled);
        inMemoryContext.Context.Set<Match>().Add(match);
        await inMemoryContext.Context.SaveChangesAsync();

        var response = await CreateService().GetSinglePageAsync(new HomeSearchRequestData(), new PageRequestData());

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

    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsTheRequestedPage()
    {
        var matches = Enumerable.Range(2, 5).Select(i => AddMatch(TestData.Today.AddDays(i))).ToList();
        await inMemoryContext.SaveChangesAsync();

        var response = await CreateService().GetSinglePageAsync(
            new HomeSearchRequestData(), new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { matches[2].Id, matches[3].Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------------- sport options and the home model ----------------

    [TestMethod]
    public async Task GetSportOptionsAsync_ReturnsTheSportsOrderedByName()
    {
        inMemoryContext.Context.Set<Sport>().AddRange(TestData.NewSport("Tennis"), TestData.NewSport("Basketball"));
        await inMemoryContext.Context.SaveChangesAsync();

        var response = await CreateService().GetSportOptionsAsync();

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(new[] { "Basketball", "Tennis" }, response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_CombinesThePageAndTheSportOptions()
    {
        var football = TestData.NewSport("Football");
        var match = AddMatch(sport: football);
        inMemoryContext.Context.Set<Sport>().Add(TestData.NewSport("Aikido"));
        await inMemoryContext.Context.SaveChangesAsync();

        var response = await CreateService().GetMainResponseModelAsync(new HomeSearchRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(match.Id, response.ResponseData.Page.PageItems.Single().Id);
        CollectionAssert.AreEqual(
            new[] { "Aikido", "Football" },
            response.ResponseData.SportOptions.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenTheSearchIsInvalid_ReturnsTheErrors()
    {
        var response = await CreateService().GetMainResponseModelAsync(
            new HomeSearchRequestData { SportId = Guid.NewGuid() }, new PageRequestData());

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, nameof(HomeSearchRequestData.SportId));
    }
}
