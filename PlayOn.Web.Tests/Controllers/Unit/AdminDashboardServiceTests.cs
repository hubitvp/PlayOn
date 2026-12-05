using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;

namespace PlayOn.Services.Tests;

[TestClass]
public class AdminDashboardServiceTests
{
    private sealed class Fixture
    {
        public Fixture(
            IEnumerable<ApplicationUser>? users = null,
            IEnumerable<Match>? matches = null,
            IEnumerable<Sport>? sports = null,
            IEnumerable<Venue>? venues = null,
            IEnumerable<PlayerRating>? ratings = null)
        {
            Users = new RepositoryMock<ApplicationUser>(users);
            Matches = new RepositoryMock<Match>(matches);
            Sports = new RepositoryMock<Sport>(sports);
            Venues = new RepositoryMock<Venue>(venues);
            Ratings = new RepositoryMock<PlayerRating>(ratings);

            Sut = new AdminDashboardService(
                Users.Object,
                Matches.Object,
                Sports.Object,
                Venues.Object,
                Ratings.Object,
                Clock.Provider);
        }

        public TestClock Clock { get; } = new();

        public RepositoryMock<ApplicationUser> Users { get; }

        public RepositoryMock<Match> Matches { get; }

        public RepositoryMock<Sport> Sports { get; }

        public RepositoryMock<Venue> Venues { get; }

        public RepositoryMock<PlayerRating> Ratings { get; }

        public AdminDashboardService Sut { get; }
    }

    [TestMethod]
    public async Task GetDashboardAsync_WithNoData_ReturnsAllZerosAndNoUpcomingMatches()
    {
        var f = new Fixture();

        var response = await f.Sut.GetDashboardAsync();

        ResponseAssert.Succeeded(response);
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

    [TestMethod]
    public async Task GetDashboardAsync_CountsUsersAndActiveUsers()
    {
        var users = new[]
        {
            TestData.NewUser("A", isActive: true),
            TestData.NewUser("B", isActive: true),
            TestData.NewUser("C", isActive: false)
        };
        var f = new Fixture(users: users);

        var response = await f.Sut.GetDashboardAsync();

        Assert.AreEqual(3, response.ResponseData.UsersCount);
        Assert.AreEqual(2, response.ResponseData.ActiveUsersCount);
    }

    [TestMethod]
    public async Task GetDashboardAsync_CountsSportsAndRatings()
    {
        var f = new Fixture(
            sports: new[] { TestData.NewSport("A"), TestData.NewSport("B"), TestData.NewSport("C") },
            ratings: new[] { new PlayerRating(), new PlayerRating() });

        var response = await f.Sut.GetDashboardAsync();

        Assert.AreEqual(3, response.ResponseData.SportsCount);
        Assert.AreEqual(2, response.ResponseData.RatingsCount);
    }

    [TestMethod]
    public async Task GetDashboardAsync_CountsMatchesByTheirState()
    {
        var today = new TestClock().Today;

        var upcomingOpen = new MatchScenario(today.AddDays(1), status: MatchStatus.Open);
        var upcomingConfirmed = new MatchScenario(today.AddDays(2), status: MatchStatus.Confirmed);
        var pastOpen = new MatchScenario(today.AddDays(-1), status: MatchStatus.Open);
        var cancelled = new MatchScenario(today.AddDays(3), status: MatchStatus.Cancelled);
        var deleted = new MatchScenario(today.AddDays(1), status: MatchStatus.Open);
        deleted.Match.IsDeleted = true;
        var withoutEvent = new MatchScenario(today.AddDays(1), status: MatchStatus.Open);
        withoutEvent.Match.Event = null;

        var f = new Fixture(matches: new[]
        {
            upcomingOpen.Match, upcomingConfirmed.Match, pastOpen.Match,
            cancelled.Match, deleted.Match, withoutEvent.Match
        });

        var response = await f.Sut.GetDashboardAsync();

        // Deleted matches and matches without a booked slot are not counted at all.
        Assert.AreEqual(4, response.ResponseData.MatchesCount);
        Assert.AreEqual(1, response.ResponseData.CancelledMatchesCount);
        // Upcoming = open or confirmed with a slot dated today or later.
        Assert.AreEqual(2, response.ResponseData.UpcomingMatchesCount);
    }

    [TestMethod]
    public async Task GetDashboardAsync_CountsVenuesAndFreeVenues()
    {
        var today = new TestClock().Today;

        var booked = new MatchScenario(today.AddDays(1)).Venue;
        var freeFuture = TestData.NewVenue(today.AddDays(2), "Free future");
        var freeToday = TestData.NewVenue(today, "Free today");
        var freePast = TestData.NewVenue(today.AddDays(-2), "Free past");
        var deleted = TestData.NewVenue(today.AddDays(2), "Deleted", isDeleted: true);

        var f = new Fixture(venues: new[] { booked, freeFuture, freeToday, freePast, deleted });

        var response = await f.Sut.GetDashboardAsync();

        // The deleted venue is excluded from both numbers.
        Assert.AreEqual(4, response.ResponseData.VenuesCount);
        // Free = not deleted, no match booked, dated today or later.
        Assert.AreEqual(2, response.ResponseData.FreeVenuesCount);
    }

    [TestMethod]
    public async Task GetDashboardAsync_ListsUpcomingMatchesSoonestFirst_WithMappedDetails()
    {
        var today = new TestClock().Today;

        var later = new MatchScenario(today.AddDays(5), new TimeOnly(10, 0), title: "Later");
        var soonEvening = new MatchScenario(today.AddDays(1), new TimeOnly(20, 0), title: "Soon evening");
        var soonMorning = new MatchScenario(
            today.AddDays(1),
            new TimeOnly(8, 0),
            status: MatchStatus.Confirmed,
            title: "Soon morning",
            maxPlayers: 8,
            venueName: "Hall 3",
            city: "Varna",
            sportName: "Volleyball");
        soonMorning.AddParticipants(3, ParticipantStatus.Joined);
        soonMorning.AddParticipant(ParticipantStatus.Waitlisted);
        soonMorning.AddParticipant(ParticipantStatus.Cancelled);

        var f = new Fixture(matches: new[] { later.Match, soonEvening.Match, soonMorning.Match });

        var response = await f.Sut.GetDashboardAsync();

        var list = response.ResponseData.UpcomingMatches;
        CollectionAssert.AreEqual(
            new[] { "Soon morning", "Soon evening", "Later" },
            list.Select(x => x.Title).ToList());

        var first = list[0];
        Assert.AreEqual(soonMorning.Match.Id, first.Id);
        Assert.AreEqual("Volleyball", first.SportName);
        Assert.AreEqual("Hall 3", first.VenueName);
        Assert.AreEqual("Varna", first.City);
        Assert.AreEqual(today.AddDays(1), first.Date);
        Assert.AreEqual(new TimeOnly(8, 0), first.StartsAt);
        Assert.AreEqual(3, first.Joined, "Only joined players are counted.");
        Assert.AreEqual(8, first.MaxPlayers);
        Assert.AreEqual(MatchStatus.Confirmed, first.Status);
    }

    [TestMethod]
    public async Task GetDashboardAsync_LimitsTheUpcomingList_ButStillCountsAllUpcomingMatches()
    {
        var today = new TestClock().Today;
        var total = AdminDashboard.UpcomingMatchesToShow + 2;

        var matches = Enumerable.Range(1, total)
            .Select(i => new MatchScenario(today.AddDays(i), title: $"Match {i}").Match)
            .ToList();
        var f = new Fixture(matches: matches);

        var response = await f.Sut.GetDashboardAsync();

        Assert.AreEqual(total, response.ResponseData.UpcomingMatchesCount);
        Assert.AreEqual(AdminDashboard.UpcomingMatchesToShow, response.ResponseData.UpcomingMatches.Count);
        Assert.AreEqual("Match 1", response.ResponseData.UpcomingMatches[0].Title);
    }

    [TestMethod]
    public async Task GetDashboardAsync_NeverWritesToAnyRepository()
    {
        var f = new Fixture(users: new[] { TestData.NewUser() });

        await f.Sut.GetDashboardAsync();

        Assert.AreEqual(0, f.Users.SaveCount + f.Matches.SaveCount + f.Sports.SaveCount
            + f.Venues.SaveCount + f.Ratings.SaveCount);
    }
}
