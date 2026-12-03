using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for VenueServiceTests.</summary>
[TestClass]
public sealed class VenueServiceTests : PlayOnServiceTest
{
    private readonly ApplicationUser organiser = TestData.NewUser("Organiser");

    private static async Task<(PlayOnDbContext DbContext, IVenueService VenueService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var venueService = serviceProvider.GetRequiredService<IVenueService>();
        return (dbContext, venueService);
    }

    /// <summary>Stores a venue that is booked by a match.</summary>
    private Match AddBookedVenue(
        PlayOnDbContext dbContext,
        DateOnly? date = null,
        MatchStatus status = MatchStatus.Open,
        bool venueDeleted = false,
        bool matchDeleted = false,
        string? venueName = null,
        TimeOnly? startsAt = null)
    {
        var sport = TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date, startsAt, venueName, isDeleted: venueDeleted);
        var match = TestData.NewMatch(organiser, sport, court, venue, status: status, isDeleted: matchDeleted);

        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
        return match;
    }

    /// <summary>Verifies GetSinglePageAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => venueService.GetSinglePageAsync(null!));
    }

    /// <summary>Verifies GetSinglePageAsync NoVenues ReturnsEmptyFirstPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NoVenues_ReturnsEmptyFirstPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await venueService.GetSinglePageAsync(new PageRequestData());

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        Assert.AreEqual(1, response.ResponseData.PageInfo.PageNumber);
        Assert.AreEqual(1, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(0, response.ResponseData.PageInfo.TotalItemsCount);
    }

    /// <summary>Verifies GetSinglePageAsync ReturnsOnlyUpcomingVenuesBookedByActiveMatches behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsOnlyUpcomingVenuesBookedByActiveMatches()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        var open = AddBookedVenue(dbContext, TestData.Today.AddDays(2), MatchStatus.Open);
        var confirmed = AddBookedVenue(dbContext, TestData.Today.AddDays(3), MatchStatus.Confirmed);
        var today = AddBookedVenue(dbContext, TestData.Today, MatchStatus.Open);

        AddBookedVenue(dbContext, TestData.Today.AddDays(2), MatchStatus.Cancelled);
        AddBookedVenue(dbContext, TestData.Today.AddDays(2), MatchStatus.Completed);
        AddBookedVenue(dbContext, TestData.Today.AddDays(2), MatchStatus.Open, matchDeleted: true);
        AddBookedVenue(dbContext, TestData.Today.AddDays(2), MatchStatus.Open, venueDeleted: true);
        AddBookedVenue(dbContext, TestData.Today.AddDays(-1), MatchStatus.Open);
        dbContext.Venues.Add(TestData.NewVenue(TestData.Today.AddDays(2))); // not booked
        await dbContext.SaveChangesAsync();

        var response = await venueService.GetSinglePageAsync(new PageRequestData());

        Assert.IsTrue(response.IsSuccess);
        CollectionAssert.AreEqual(
            new[] { today.Title, open.Title, confirmed.Title },
            response.ResponseData.PageItems.Select(x => x.MatchTitle).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalItemsCount);
    }

    /// <summary>Verifies GetSinglePageAsync UsesTheDateOfTheClock behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_UsesTheDateOfTheClock()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        AddBookedVenue(dbContext, TestData.Today);

        scope.ServiceProvider.GetRequiredService<TestTimeProvider>().Advance(TimeSpan.FromDays(1));
        var response = await venueService.GetSinglePageAsync(new PageRequestData());

        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
    }

    /// <summary>Verifies GetSinglePageAsync OrdersByDateThenByStartTime behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_OrdersByDateThenByStartTime()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        var later = AddBookedVenue(dbContext, TestData.Today.AddDays(5), startsAt: new TimeOnly(10, 0));
        var laterEvening = AddBookedVenue(dbContext, TestData.Today.AddDays(5), startsAt: new TimeOnly(20, 0));
        var sooner = AddBookedVenue(dbContext, TestData.Today.AddDays(2), startsAt: new TimeOnly(18, 0));

        var response = await venueService.GetSinglePageAsync(new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { sooner.Title, later.Title, laterEvening.Title },
            response.ResponseData.PageItems.Select(x => x.MatchTitle).ToList());
    }

    /// <summary>Verifies GetSinglePageAsync MapsVenueCourtAndMatch behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MapsVenueCourtAndMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport(icon: SportIcon.Basketball);
        var court = TestData.NewCourt("Court One", capacity: 12, hourlyPrice: 35.5m, surface: Surface.Hardwood, sports: sport);
        var venue = TestData.NewVenue(TestData.Today.AddDays(4), new TimeOnly(19, 30), "Arena", "Plovdiv", "5 Sport Street");
        var match = TestData.NewMatch(organiser, sport, court, venue, title: "Friday hoops");
        dbContext.Matches.Add(match);
        await dbContext.SaveChangesAsync();

        var response = await venueService.GetSinglePageAsync(new PageRequestData());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(venue.Id, item.Id);
        Assert.AreEqual("Arena", item.Name);
        Assert.AreEqual("5 Sport Street", item.Address);
        Assert.AreEqual("Plovdiv", item.City);
        Assert.AreEqual(TestData.Today.AddDays(4), item.Date);
        Assert.AreEqual(new TimeOnly(19, 30), item.StartsAt);
        Assert.AreEqual(venue.OpensAt, item.OpensAt);
        Assert.AreEqual(venue.ClosesAt, item.ClosesAt);
        Assert.AreEqual(match.Id, item.MatchId);
        Assert.AreEqual("Friday hoops", item.MatchTitle);
        Assert.AreEqual("Court One", item.Court.Name);
        Assert.AreEqual(12, item.Court.Capacity);
        Assert.AreEqual(35.5m, item.Court.HourlyPrice);
        Assert.AreEqual(Surface.Hardwood, item.Court.Surface);
        Assert.AreEqual(SportIcon.Basketball, item.Court.SportIcon);
    }

    /// <summary>Verifies GetSinglePageAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        var matches = Enumerable.Range(1, 5)
            .Select(i => AddBookedVenue(dbContext, TestData.Today.AddDays(i)))
            .ToList();

        var response = await venueService.GetSinglePageAsync(new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { matches[2].Title, matches[3].Title },
            response.ResponseData.PageItems.Select(x => x.MatchTitle).ToList());
        Assert.AreEqual(2, response.ResponseData.PageInfo.PageNumber);
        Assert.AreEqual(2, response.ResponseData.PageInfo.PageSize);
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    /// <summary>Verifies GetSinglePageAsync LastPageHoldsTheRemainder behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_LastPageHoldsTheRemainder()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        for (var i = 1; i <= 5; i++)
        {
            AddBookedVenue(dbContext, TestData.Today.AddDays(i));
        }

        var response = await venueService.GetSinglePageAsync(new PageRequestData { PageNumber = 3, PageSize = 2 });

        Assert.AreEqual(1, response.ResponseData.PageItems.Count);
    }

    [TestMethod]
    [DataRow(99, 3)]
    [DataRow(0, 1)]
    /// <summary>Verifies GetSinglePageAsync OutOfRangePageNumber IsClamped behavior.</summary>
    [DataRow(-4, 1)]
    public async Task GetSinglePageAsync_OutOfRangePageNumber_IsClamped(int requested, int expected)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        for (var i = 1; i <= 5; i++)
        {
            AddBookedVenue(dbContext, TestData.Today.AddDays(i));
        }

        var response = await venueService.GetSinglePageAsync(new PageRequestData { PageNumber = requested, PageSize = 2 });

        Assert.AreEqual(expected, response.ResponseData.PageInfo.PageNumber);
    }

    [TestMethod]
    [DataRow(0, 1)]
    [DataRow(-5, 1)]
    /// <summary>Verifies GetSinglePageAsync OutOfRangePageSize IsClamped behavior.</summary>
    [DataRow(1000, 50)]
    public async Task GetSinglePageAsync_OutOfRangePageSize_IsClamped(int requested, int expected)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, venueService) = await CreateServicesAsync(scope.ServiceProvider);

        AddBookedVenue(dbContext, TestData.Today.AddDays(1));

        var response = await venueService.GetSinglePageAsync(new PageRequestData { PageSize = requested });

        Assert.AreEqual(expected, response.ResponseData.PageInfo.PageSize);
    }
}
