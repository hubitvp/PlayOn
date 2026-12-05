using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Home.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class HomeServiceTests
{
    private sealed class HomeServiceWithFailedSportOptions(
        PlayOn.Data.RepositoryContract.IRepository<Match> matches,
        PlayOn.Data.RepositoryContract.IRepository<Sport> sports,
        TimeProvider timeProvider)
        : HomeService(matches, sports, timeProvider)
    {
        public int SportOptionsCallCount { get; private set; }

        public override Task<ServiceResponse<IReadOnlyList<PlayOn.Services.Data.Home.ResponseModels.HomeSportOptionsResponseModel>>>
            GetSportOptionsAsync()
        {
            SportOptionsCallCount++;
            return Task.FromResult(
                ServiceResponse<IReadOnlyList<PlayOn.Services.Data.Home.ResponseModels.HomeSportOptionsResponseModel>>
                    .Failure("Sport options unavailable."));
        }
    }

    private sealed class Fixture
    {
        public Fixture(IEnumerable<Match>? matches = null, IEnumerable<Sport>? sports = null)
        {
            Matches = new RepositoryMock<Match>(matches);
            Sports = new RepositoryMock<Sport>(sports);
            Sut = new HomeService(Matches.Object, Sports.Object, Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public RepositoryMock<Match> Matches { get; }

        public RepositoryMock<Sport> Sports { get; }

        public HomeService Sut { get; }

        public DateOnly Tomorrow => Clock.Today.AddDays(HomeSearchRules.EarliestStartOffsetDays);
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    private static List<string> Titles(PageResult<PlayOn.Services.Data.Home.ResponseModels.HomeMatchCardResponseModel> page)
        => page.PageItems.Select(x => x.Title).ToList();

    [TestMethod]
    public async Task GetSinglePageAsync_NullSearch_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => f.Sut.GetSinglePageAsync(null!, Page()));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_UnknownSport_ReturnsFailureOnTheSportMember()
    {
        var f = new Fixture(sports: new[] { TestData.NewSport() });

        var response = await f.Sut.GetSinglePageAsync(
            new HomeSearchRequestData { SportId = Guid.NewGuid() }, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.InvalidSport, response);
        ResponseAssert.HasErrorOnMember(nameof(HomeSearchRequestData.SportId), response);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_DefaultStart_ExcludesTodayAndIncludesTomorrow()
    {
        var f = new Fixture();
        var today = new MatchScenario(f.Clock.Today, title: "Today");
        var tomorrow = new MatchScenario(f.Tomorrow, title: "Tomorrow");
        var past = new MatchScenario(f.Clock.Today.AddDays(-3), title: "Past");
        var sut = new Fixture(new[] { today.Match, tomorrow.Match, past.Match });

        var response = await sut.Sut.GetSinglePageAsync(new HomeSearchRequestData(), Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(new[] { "Tomorrow" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_FromDateInTheFuture_IsUsedAsTheStart()
    {
        var clock = new TestClock();
        var early = new MatchScenario(clock.Today.AddDays(2), title: "Early");
        var late = new MatchScenario(clock.Today.AddDays(10), title: "Late");
        var f = new Fixture(new[] { early.Match, late.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new HomeSearchRequestData { From = clock.Today.AddDays(5) }, Page());

        CollectionAssert.AreEqual(new[] { "Late" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_FromDateInThePast_FallsBackToTomorrow()
    {
        var clock = new TestClock();
        var today = new MatchScenario(clock.Today, title: "Today");
        var tomorrow = new MatchScenario(clock.Today.AddDays(1), title: "Tomorrow");
        var f = new Fixture(new[] { today.Match, tomorrow.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new HomeSearchRequestData { From = clock.Today.AddDays(-4) }, Page());

        CollectionAssert.AreEqual(new[] { "Tomorrow" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_ShowsOnlyOpenOrConfirmedUndeletedMatchesWithAnUndeletedVenue()
    {
        var d = new TestClock().Today.AddDays(2);
        var open = new MatchScenario(d, status: MatchStatus.Open, title: "Open");
        var confirmed = new MatchScenario(d, status: MatchStatus.Confirmed, title: "Confirmed");
        var cancelled = new MatchScenario(d, status: MatchStatus.Cancelled, title: "Cancelled");
        var completed = new MatchScenario(d, status: MatchStatus.Completed, title: "Completed");
        var deleted = new MatchScenario(d, title: "Deleted");
        deleted.Match.IsDeleted = true;
        var venueDeleted = new MatchScenario(d, title: "VenueDeleted");
        venueDeleted.Venue.IsDeleted = true;
        var noEvent = new MatchScenario(d, title: "NoEvent");
        noEvent.Match.Event = null;

        var f = new Fixture(new[]
        {
            open.Match, confirmed.Match, cancelled.Match, completed.Match,
            deleted.Match, venueDeleted.Match, noEvent.Match
        });

        var response = await f.Sut.GetSinglePageAsync(new HomeSearchRequestData(), Page());

        CollectionAssert.AreEquivalent(new[] { "Open", "Confirmed" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SportFilter_ReturnsOnlyMatchesOfThatSport()
    {
        var d = new TestClock().Today.AddDays(2);
        var football = new MatchScenario(d, title: "Football game", sportName: "Football");
        var tennis = new MatchScenario(d, title: "Tennis game", sportName: "Tennis");
        var f = new Fixture(
            new[] { football.Match, tennis.Match },
            new[] { football.Sport, tennis.Sport });

        var response = await f.Sut.GetSinglePageAsync(
            new HomeSearchRequestData { SportId = tennis.Sport.Id }, Page());

        CollectionAssert.AreEqual(new[] { "Tennis game" }, Titles(response.ResponseData));
    }

    [TestMethod]
    [DataRow("Sofia")]
    [DataRow("Sof")]
    [DataRow("Sofia, Bulgaria")]
    public async Task GetSinglePageAsync_CityFilter_MatchesWhenEitherSideContainsTheOther(string city)
    {
        var d = new TestClock().Today.AddDays(2);
        var sofia = new MatchScenario(d, title: "In Sofia", city: "Sofia");
        var varna = new MatchScenario(d, title: "In Varna", city: "Varna");
        var f = new Fixture(new[] { sofia.Match, varna.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new HomeSearchRequestData { City = $"  {city}  " }, Page());

        CollectionAssert.AreEqual(new[] { "In Sofia" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_OrdersBySlotDateThenStartTime()
    {
        var d = new TestClock().Today.AddDays(2);
        var later = new MatchScenario(d.AddDays(1), new TimeOnly(8, 0), title: "Later day");
        var evening = new MatchScenario(d, new TimeOnly(21, 0), title: "Evening");
        var morning = new MatchScenario(d, new TimeOnly(9, 0), title: "Morning");
        var f = new Fixture(new[] { later.Match, evening.Match, morning.Match });

        var response = await f.Sut.GetSinglePageAsync(new HomeSearchRequestData(), Page());

        CollectionAssert.AreEqual(new[] { "Morning", "Evening", "Later day" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheMatchCard()
    {
        var d = new TestClock().Today.AddDays(2);
        var s = new MatchScenario(
            d, new TimeOnly(19, 30), MatchStatus.Confirmed, "Card", maxPlayers: 12, durationMinutes: 90,
            venueName: "Hall 1", city: "Ruse", sportName: "Futsal", pricePerPlayer: 7.5m);
        s.AddParticipants(4, ParticipantStatus.Joined);
        s.AddParticipants(2, ParticipantStatus.Waitlisted);
        s.AddParticipant(ParticipantStatus.Cancelled);
        var f = new Fixture(new[] { s.Match });

        var response = await f.Sut.GetSinglePageAsync(new HomeSearchRequestData(), Page());

        var card = response.ResponseData.PageItems.Single();
        Assert.AreEqual(s.Match.Id, card.Id);
        Assert.AreEqual("Futsal", card.SportName);
        Assert.AreEqual("Hall 1", card.VenueName);
        Assert.AreEqual("Ruse", card.City);
        Assert.AreEqual(d, card.Date);
        Assert.AreEqual(new TimeOnly(19, 30), card.StartsAt);
        Assert.AreEqual(90, card.DurationMinutes);
        Assert.AreEqual(4, card.Joined);
        Assert.AreEqual(2, card.Waitlisted);
        Assert.AreEqual(12, card.MaxPlayers);
        Assert.AreEqual(7.5m, card.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, card.Status);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SecondPage_ReturnsTheRemainingMatches()
    {
        var d = new TestClock().Today.AddDays(2);
        var matches = Enumerable.Range(0, 5)
            .Select(i => new MatchScenario(d, new TimeOnly(8, 0).AddHours(i), title: $"M{i}").Match)
            .ToList();
        var f = new Fixture(matches);

        var response = await f.Sut.GetSinglePageAsync(new HomeSearchRequestData(), Page(number: 2, size: 3));

        CollectionAssert.AreEqual(new[] { "M3", "M4" }, Titles(response.ResponseData));
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSportOptionsAsync_ReturnsSportsOrderedByName()
    {
        var f = new Fixture(sports: new[] { TestData.NewSport("Tennis"), TestData.NewSport("Basketball") });

        var response = await f.Sut.GetSportOptionsAsync();

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(
            new[] { "Basketball", "Tennis" },
            response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_CombinesPageAndSportOptions()
    {
        var clock = new TestClock();
        var s = new MatchScenario(clock.Today.AddDays(2), title: "Game");
        var f = new Fixture(new[] { s.Match }, new[] { s.Sport });

        var response = await f.Sut.GetMainResponseModelAsync(new HomeSearchRequestData(), Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(1, response.ResponseData.Page.PageItems.Count);
        Assert.AreEqual(s.Sport.Id, response.ResponseData.SportOptions.Single().Id);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenThePageFails_ReturnsTheSameErrors()
    {
        var f = new Fixture();

        var response = await f.Sut.GetMainResponseModelAsync(
            new HomeSearchRequestData { SportId = Guid.NewGuid() }, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.InvalidSport, response);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenSportOptionsFail_ReturnsTheirErrors()
    {
        var clock = new TestClock();
        var match = new MatchScenario(clock.Today.AddDays(2));
        var matches = new RepositoryMock<Match>(new[] { match.Match });
        var sports = new RepositoryMock<Sport>();
        var sut = new HomeServiceWithFailedSportOptions(matches.Object, sports.Object, clock.Provider);

        var response = await sut.GetMainResponseModelAsync(new HomeSearchRequestData(), Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError("Sport options unavailable.", response);
        Assert.AreEqual(1, sut.SportOptionsCallCount);
    }
}
