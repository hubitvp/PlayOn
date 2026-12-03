using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for AdminDashboardServiceTests.</summary>
[TestClass]
public sealed class AdminDashboardServiceTests : PlayOnServiceTest
{
    private readonly ApplicationUser organiser = TestData.NewUser("Organiser");

    private static async Task<(PlayOnDbContext DbContext, IAdminDashboardService AdminDashboardService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var adminDashboardService = serviceProvider.GetRequiredService<IAdminDashboardService>();
        return (dbContext, adminDashboardService);
    }

    private Match AddMatch(
        PlayOnDbContext dbContext,
        DateOnly date,
        MatchStatus status = MatchStatus.Open,
        bool isDeleted = false,
        TimeOnly? startsAt = null,
        Sport? sport = null,
        string? title = null)
    {
        sport ??= TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date, startsAt);
        var match = TestData.NewMatch(organiser, sport, court, venue, title: title, status: status, isDeleted: isDeleted);

        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
        return match;
    }

    /// <summary>Verifies GetDashboardAsync EmptyDatabase ReturnsZeros behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_EmptyDatabase_ReturnsZeros()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await adminDashboardService.GetDashboardAsync();

        ResponseAssert.IsSuccess(response);
        var data = response.ResponseData;
        Assert.AreEqual(0, data.UsersCount);
        Assert.AreEqual(0, data.ActiveUsersCount);
        Assert.AreEqual(0, data.MatchesCount);
        Assert.AreEqual(0, data.UpcomingMatchesCount);
        Assert.AreEqual(0, data.CancelledMatchesCount);
        Assert.AreEqual(0, data.SportsCount);
        Assert.AreEqual(0, data.VenuesCount);
        Assert.AreEqual(0, data.FreeVenuesCount);
        Assert.AreEqual(0, data.RatingsCount);
        Assert.AreEqual(0, data.UpcomingMatches.Count);
    }

    /// <summary>Verifies GetDashboardAsync CountsUsers behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_CountsUsers()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        dbContext.Users.AddRange(
            TestData.NewUser(isActive: true),
            TestData.NewUser(isActive: true),
            TestData.NewUser(isActive: false));
        await dbContext.SaveChangesAsync();

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(3, data.UsersCount);
        Assert.AreEqual(2, data.ActiveUsersCount);
    }

    /// <summary>Verifies GetDashboardAsync CountsMatchesByStatusAndIgnoresDeletedOnes behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_CountsMatchesByStatusAndIgnoresDeletedOnes()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext, TestData.Today.AddDays(1), MatchStatus.Open);
        AddMatch(dbContext, TestData.Today.AddDays(3), MatchStatus.Confirmed);
        AddMatch(dbContext, TestData.Today.AddDays(2), MatchStatus.Cancelled);
        AddMatch(dbContext, TestData.Today.AddDays(-4), MatchStatus.Completed);
        AddMatch(dbContext, TestData.Today.AddDays(-1), MatchStatus.Open); // already in the past
        AddMatch(dbContext, TestData.Today.AddDays(2), MatchStatus.Open, isDeleted: true);

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(5, data.MatchesCount);
        Assert.AreEqual(2, data.UpcomingMatchesCount);
        Assert.AreEqual(1, data.CancelledMatchesCount);
    }

    /// <summary>Verifies GetDashboardAsync IgnoresMatchesWithoutEvent behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_IgnoresMatchesWithoutEvent()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        var organiser = TestData.NewUser();
        var match = TestData.NewMatch(organiser, TestData.NewSport(), TestData.NewCourt(), TestData.NewVenue());
        match.Event = null;
        dbContext.Matches.Add(match);
        await dbContext.SaveChangesAsync();

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(0, data.MatchesCount);
        Assert.AreEqual(0, data.UpcomingMatchesCount);
    }

    /// <summary>Verifies GetDashboardAsync TodayCountsAsUpcoming UntilTheDateChanges behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_TodayCountsAsUpcoming_UntilTheDateChanges()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext, TestData.Today);

        var before = (await adminDashboardService.GetDashboardAsync()).ResponseData;
        scope.ServiceProvider.GetRequiredService<TestTimeProvider>().Advance(TimeSpan.FromDays(1));
        var after = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(1, before.UpcomingMatchesCount);
        Assert.AreEqual(0, after.UpcomingMatchesCount);
    }

    /// <summary>Verifies GetDashboardAsync CountsSportsAndRatings behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_CountsSportsAndRatings()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddMatch(dbContext, TestData.Today.AddDays(1));
        var rater = TestData.NewUser();
        var rated = TestData.NewUser();
        var ratings = new[]
        {
            TestData.NewRating(match, rater, rated),
            TestData.NewRating(match, rated, rater)
        };
        dbContext.PlayerRatings.AddRange(ratings);
        dbContext.Users.AddRange(rater, rated);
        dbContext.Sports.Add(TestData.NewSport());
        await dbContext.SaveChangesAsync();

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(2, data.SportsCount); // the one of the match and the extra one
        Assert.AreEqual(2, data.RatingsCount);
    }

    /// <summary>Verifies GetDashboardAsync CountsVenuesAndFreeVenues behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_CountsVenuesAndFreeVenues()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        AddMatch(dbContext, TestData.Today.AddDays(1)); // booked venue
        dbContext.Venues.AddRange(
            TestData.NewVenue(TestData.Today.AddDays(2)),               // free
            TestData.NewVenue(TestData.Today),                          // free (today still counts)
            TestData.NewVenue(TestData.Today.AddDays(-2)),              // not booked but in the past
            TestData.NewVenue(TestData.Today.AddDays(2), isDeleted: true));
        await dbContext.SaveChangesAsync();

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(4, data.VenuesCount);    // deleted venue is not counted
        Assert.AreEqual(2, data.FreeVenuesCount);
    }

    /// <summary>Verifies GetDashboardAsync ListsTheNextMatchesOnly AndKeepsTheTotalCount behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_ListsTheNextMatchesOnly_AndKeepsTheTotalCount()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        var limit = AdminDashboard.UpcomingMatchesToShow;
        var matches = Enumerable.Range(1, limit + 2)
            .Select(i => AddMatch(dbContext, TestData.Today.AddDays(i)))
            .ToList();

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        Assert.AreEqual(limit + 2, data.UpcomingMatchesCount);
        CollectionAssert.AreEqual(
            matches.Take(limit).Select(x => x.Id).ToList(),
            data.UpcomingMatches.Select(x => x.Id).ToList());
    }

    /// <summary>Verifies GetDashboardAsync OrdersUpcomingMatchesByDateThenStartTime behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_OrdersUpcomingMatchesByDateThenStartTime()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        var lateToday = AddMatch(dbContext, TestData.Today.AddDays(2), startsAt: new TimeOnly(21, 0));
        var earlyToday = AddMatch(dbContext, TestData.Today.AddDays(2), startsAt: new TimeOnly(9, 0));
        var sooner = AddMatch(dbContext, TestData.Today.AddDays(1));

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        CollectionAssert.AreEqual(
            new[] { sooner.Id, earlyToday.Id, lateToday.Id },
            data.UpcomingMatches.Select(x => x.Id).ToList());
    }

    /// <summary>Verifies GetDashboardAsync MapsAnUpcomingMatch behavior.</summary>
    [TestMethod]
    public async Task GetDashboardAsync_MapsAnUpcomingMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminDashboardService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport("Padel");
        var match = AddMatch(dbContext, TestData.Today.AddDays(3), MatchStatus.Confirmed, startsAt: new TimeOnly(19, 0), sport: sport, title: "Padel night");
        var participants = new[]
        {
            TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Joined),
            TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Joined),
            TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted),
            TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Cancelled)
        };
        dbContext.MatchParticipants.AddRange(participants);
        dbContext.Users.AddRange(participants.Select(x => x.User));
        await dbContext.SaveChangesAsync();

        var data = (await adminDashboardService.GetDashboardAsync()).ResponseData;

        var item = data.UpcomingMatches.Single();
        Assert.AreEqual(match.Id, item.Id);
        Assert.AreEqual("Padel night", item.Title);
        Assert.AreEqual("Padel", item.SportName);
        Assert.AreEqual(match.Event!.Venue.Name, item.VenueName);
        Assert.AreEqual(match.Event.Venue.City, item.City);
        Assert.AreEqual(TestData.Today.AddDays(3), item.Date);
        Assert.AreEqual(new TimeOnly(19, 0), item.StartsAt);
        Assert.AreEqual(2, item.Joined);
        Assert.AreEqual(match.MaxPlayers, item.MaxPlayers);
        Assert.AreEqual(MatchStatus.Confirmed, item.Status);
    }
}
