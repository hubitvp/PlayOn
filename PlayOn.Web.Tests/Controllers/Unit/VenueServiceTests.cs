using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Data;

namespace PlayOn.Services.Tests;

[TestClass]
public class VenueServiceTests
{
    private sealed class Fixture
    {
        public Fixture(IEnumerable<Venue> venues)
        {
            Venues = new RepositoryMock<Venue>(venues);
            Sut = new VenueService(Venues.Object, Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public RepositoryMock<Venue> Venues { get; }

        public VenueService Sut { get; }
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    [TestMethod]
    public async Task GetSinglePageAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture(Array.Empty<Venue>());

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => f.Sut.GetSinglePageAsync(null!));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsOnlyUpcomingVenuesWithOpenOrConfirmedMatches()
    {
        var clock = new TestClock();
        var today = clock.Today;

        var openToday = new MatchScenario(today, status: MatchStatus.Open, title: "Open today");
        var confirmedLater = new MatchScenario(today.AddDays(2), status: MatchStatus.Confirmed, title: "Confirmed later");
        var inThePast = new MatchScenario(today.AddDays(-1), status: MatchStatus.Open, title: "Past");
        var cancelled = new MatchScenario(today.AddDays(1), status: MatchStatus.Cancelled, title: "Cancelled");
        var completed = new MatchScenario(today.AddDays(1), status: MatchStatus.Completed, title: "Completed");
        var deletedMatch = new MatchScenario(today.AddDays(1), status: MatchStatus.Open, title: "Deleted match");
        deletedMatch.Match.IsDeleted = true;
        var deletedVenue = new MatchScenario(today.AddDays(1), status: MatchStatus.Open, title: "Deleted venue");
        deletedVenue.Venue.IsDeleted = true;
        var freeVenue = TestData.NewVenue(today.AddDays(1), name: "No match here");

        var f = new Fixture(new[]
        {
            openToday.Venue, confirmedLater.Venue, inThePast.Venue, cancelled.Venue,
            completed.Venue, deletedMatch.Venue, deletedVenue.Venue, freeVenue
        });

        var response = await f.Sut.GetSinglePageAsync(Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(
            new[] { "Open today", "Confirmed later" },
            response.ResponseData.PageItems.Select(x => x.MatchTitle).ToList());
        Assert.AreEqual(2, response.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_OrdersByDateThenStartTime()
    {
        var today = new TestClock().Today;

        var laterDay = new MatchScenario(today.AddDays(3), new TimeOnly(9, 0), title: "Later day");
        var eveningToday = new MatchScenario(today.AddDays(1), new TimeOnly(20, 0), title: "Evening");
        var morningToday = new MatchScenario(today.AddDays(1), new TimeOnly(8, 30), title: "Morning");

        var f = new Fixture(new[] { laterDay.Venue, eveningToday.Venue, morningToday.Venue });

        var response = await f.Sut.GetSinglePageAsync(Page());

        CollectionAssert.AreEqual(
            new[] { "Morning", "Evening", "Later day" },
            response.ResponseData.PageItems.Select(x => x.MatchTitle).ToList());
    }

    [TestMethod]
    public async Task GetSinglePageAsync_MapsVenueCourtAndMatchDetails()
    {
        var today = new TestClock().Today;
        var scenario = new MatchScenario(
            today.AddDays(1),
            new TimeOnly(19, 15),
            title: "Derby",
            venueName: "National Arena",
            city: "Plovdiv",
            courtCapacity: 14);
        var f = new Fixture(new[] { scenario.Venue });

        var response = await f.Sut.GetSinglePageAsync(Page());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(scenario.Venue.Id, item.Id);
        Assert.AreEqual("National Arena", item.Name);
        Assert.AreEqual("Plovdiv", item.City);
        Assert.AreEqual(scenario.Venue.Address, item.Address);
        Assert.AreEqual(new TimeOnly(19, 15), item.StartsAt);
        Assert.AreEqual(scenario.Venue.OpensAt, item.OpensAt);
        Assert.AreEqual(scenario.Venue.ClosesAt, item.ClosesAt);
        Assert.AreEqual(scenario.Match.Id, item.MatchId);
        Assert.AreEqual("Derby", item.MatchTitle);
        Assert.AreEqual(scenario.Court.Name, item.Court.Name);
        Assert.AreEqual(14, item.Court.Capacity);
        Assert.AreEqual(scenario.Court.HourlyPrice, item.Court.HourlyPrice);
        Assert.AreEqual(scenario.Sport.Icon, item.Court.SportIcon);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SecondPage_ReturnsTheRemainingItemsAndPagingInfo()
    {
        var today = new TestClock().Today;
        var venues = Enumerable.Range(1, 5)
            .Select(i => new MatchScenario(today.AddDays(i), title: $"Match {i}").Venue)
            .ToList();
        var f = new Fixture(venues);

        var response = await f.Sut.GetSinglePageAsync(Page(number: 3, size: 2));

        var page = response.ResponseData;
        CollectionAssert.AreEqual(new[] { "Match 5" }, page.PageItems.Select(x => x.MatchTitle).ToList());
        Assert.AreEqual(3, page.PageInfo.PageNumber);
        Assert.AreEqual(2, page.PageInfo.PageSize);
        Assert.AreEqual(5, page.PageInfo.TotalItemsCount);
        Assert.AreEqual(3, page.PageInfo.TotalPages);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_PageNumberBeyondLastPage_IsClampedToLastPage()
    {
        var today = new TestClock().Today;
        var venues = Enumerable.Range(1, 3)
            .Select(i => new MatchScenario(today.AddDays(i), title: $"Match {i}").Venue)
            .ToList();
        var f = new Fixture(venues);

        var response = await f.Sut.GetSinglePageAsync(Page(number: 99, size: 2));

        Assert.AreEqual(2, response.ResponseData.PageInfo.PageNumber);
        Assert.AreEqual(1, response.ResponseData.PageItems.Count);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WithNoUpcomingVenues_ReturnsAnEmptyFirstPage()
    {
        var f = new Fixture(Array.Empty<Venue>());

        var response = await f.Sut.GetSinglePageAsync(Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        Assert.AreEqual(0, response.ResponseData.PageInfo.TotalItemsCount);
        Assert.AreEqual(1, response.ResponseData.PageInfo.PageNumber);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_PageSizeAboveTheMaximum_IsClamped()
    {
        var today = new TestClock().Today;
        var venues = Enumerable.Range(1, 60)
            .Select(i => new MatchScenario(today.AddDays(1), new TimeOnly(8, 0).AddMinutes(i), title: $"M{i}").Venue)
            .ToList();
        var f = new Fixture(venues);

        var response = await f.Sut.GetSinglePageAsync(Page(size: 1000));

        Assert.AreEqual(50, response.ResponseData.PageInfo.PageSize);
        Assert.AreEqual(50, response.ResponseData.PageItems.Count);
    }
}
