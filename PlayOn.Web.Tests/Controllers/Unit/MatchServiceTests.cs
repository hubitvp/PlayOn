using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Match.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class MatchServiceTests
{
    private sealed class Fixture
    {
        public Fixture(
            IEnumerable<Match>? matches = null,
            IEnumerable<Sport>? sports = null,
            IEnumerable<Court>? courts = null,
            IEnumerable<Venue>? venues = null,
            IEnumerable<MatchParticipant>? participants = null)
        {
            Matches = new RepositoryMock<Match>(matches);
            Sports = new RepositoryMock<Sport>(sports);
            Courts = new RepositoryMock<Court>(courts);
            Venues = new RepositoryMock<Venue>(venues);
            Participants = new RepositoryMock<MatchParticipant>(participants);
            Notifications = new RepositoryMock<Notification>();

            Sut = new MatchService(
                Matches.Object, Sports.Object, Courts.Object, Venues.Object,
                Participants.Object, Notifications.Object, Clock.Provider);
        }

        /// <summary>Convenience: everything a single scenario puts in the repositories.</summary>
        public Fixture(MatchScenario s)
            : this(new[] { s.Match }, new[] { s.Sport }, new[] { s.Court }, new[] { s.Venue }, s.Participants)
        {
        }

        public TestClock Clock { get; } = new();

        public RepositoryMock<Match> Matches { get; }

        public RepositoryMock<Sport> Sports { get; }

        public RepositoryMock<Court> Courts { get; }

        public RepositoryMock<Venue> Venues { get; }

        public RepositoryMock<MatchParticipant> Participants { get; }

        public RepositoryMock<Notification> Notifications { get; }

        public MatchService Sut { get; }

        /// <summary>First date on which a booking is no longer time-locked.</summary>
        public DateOnly FirstUnlockedDate => Clock.Today.AddDays(MatchBookingRules.MinDaysAhead);
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    private static List<string> Titles(PageResult<PlayOn.Services.Data.Match.ResponseModels.MatchCardResponseModel> page)
        => page.PageItems.Select(x => x.Title).ToList();

    private static int ValidDuration()
    {
        var step = MatchRules.DurationStepInMinutes;
        return (int)Math.Ceiling(MatchRules.MinDurationInMinutes / (double)step) * step;
    }

    private static void FillValid(MatchRequestDataBase request, string title = "Evening game")
    {
        request.Title = title;
        request.Description = "Bring a white and a dark shirt.";
        request.DurationMinutes = ValidDuration();
        request.MinPlayers = MatchRules.PlayersMinLimit;
        request.MaxPlayers = MatchRules.PlayersMinLimit + 1;
        request.MinSkill = TestData.LowestSkill;
        request.MaxSkill = TestData.HighestSkill;
        request.PricePerPlayer = 5m;
    }

    private static MatchCreateRequestData CreateRequest(MatchScenario s, Venue venue, string title = "Evening game")
    {
        var request = new MatchCreateRequestData
        {
            OrganiserId = s.Organiser.Id,
            SportId = s.Sport.Id,
            CourtId = s.Court.Id,
            VenueId = venue.Id
        };
        FillValid(request, title);
        return request;
    }

    private static MatchUpdateRequestData UpdateRequest(MatchScenario s, Guid? userId = null, bool isAdmin = false)
    {
        var request = new MatchUpdateRequestData
        {
            MatchId = s.Match.Id,
            UserId = userId ?? s.Organiser.Id,
            UserIsAdmin = isAdmin,
            RowVersion = new byte[] { 9, 8, 7 }
        };
        FillValid(request, "  Renamed game  ");
        return request;
    }

    private static MatchCancelRequestData CancelRequest(MatchScenario s, Guid? userId = null, bool isAdmin = false, string reason = "  Heavy rain is forecast for the evening  ")
        => new() { MatchId = s.Match.Id, UserId = userId ?? s.Organiser.Id, UserIsAdmin = isAdmin, Reason = reason };

    /// <summary>A match comfortably outside the booking lock, on a court that fits the maximum allowed players.</summary>
    private static MatchScenario EditableMatch(MatchStatus status = MatchStatus.Open)
        => new(new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead + 5), status: status,
            courtCapacity: MatchRules.PlayersMaxLimit);

    // =====================================================================
    // GetSinglePageAsync
    // =====================================================================

    [TestMethod]
    public async Task GetSinglePageAsync_InvalidSearch_ReturnsInvalidInput()
    {
        var f = new Fixture();
        var search = new MatchSearchRequestData { SearchTerm = new string('x', MatchRules.SearchTermMaxLength + 1) };

        var response = await f.Sut.GetSinglePageAsync(search, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_UnknownSport_ReturnsFailureOnTheSportMember()
    {
        var f = new Fixture();

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { SportId = Guid.NewGuid() }, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.InvalidSport, response);
        ResponseAssert.HasErrorOnMember(nameof(MatchSearchRequestData.SportId), response);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WithoutFromDate_StartsToday()
    {
        var clock = new TestClock();
        var today = new MatchScenario(clock.Today, title: "Today");
        var yesterday = new MatchScenario(clock.Today.AddDays(-1), title: "Yesterday");
        var f = new Fixture(new[] { today.Match, yesterday.Match });

        var response = await f.Sut.GetSinglePageAsync(new MatchSearchRequestData(), Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(new[] { "Today" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_FromDate_FiltersEarlierMatches()
    {
        var clock = new TestClock();
        var early = new MatchScenario(clock.Today.AddDays(2), title: "Early");
        var late = new MatchScenario(clock.Today.AddDays(9), title: "Late");
        var f = new Fixture(new[] { early.Match, late.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { From = clock.Today.AddDays(5) }, Page());

        CollectionAssert.AreEqual(new[] { "Late" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_ShowsOnlyOpenOrConfirmedUndeletedBookedMatches()
    {
        var d = new TestClock().Today.AddDays(2);
        var open = new MatchScenario(d, status: MatchStatus.Open, title: "Open");
        var confirmed = new MatchScenario(d, status: MatchStatus.Confirmed, title: "Confirmed");
        var cancelled = new MatchScenario(d, status: MatchStatus.Cancelled, title: "Cancelled");
        var deleted = new MatchScenario(d, title: "Deleted");
        deleted.Match.IsDeleted = true;
        var venueDeleted = new MatchScenario(d, title: "VenueDeleted");
        venueDeleted.Venue.IsDeleted = true;
        var f = new Fixture(new[] { open.Match, confirmed.Match, cancelled.Match, deleted.Match, venueDeleted.Match });

        var response = await f.Sut.GetSinglePageAsync(new MatchSearchRequestData(), Page());

        CollectionAssert.AreEquivalent(new[] { "Open", "Confirmed" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SportFilter_ReturnsOnlyThatSport()
    {
        var d = new TestClock().Today.AddDays(2);
        var football = new MatchScenario(d, title: "F", sportName: "Football");
        var tennis = new MatchScenario(d, title: "T", sportName: "Tennis");
        var f = new Fixture(
            new[] { football.Match, tennis.Match }, new[] { football.Sport, tennis.Sport });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { SportId = football.Sport.Id }, Page());

        CollectionAssert.AreEqual(new[] { "F" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_CityFilter_MatchesWhenEitherSideContainsTheOther()
    {
        var d = new TestClock().Today.AddDays(2);
        var sofia = new MatchScenario(d, title: "Sofia game", city: "Sofia");
        var varna = new MatchScenario(d, title: "Varna game", city: "Varna");
        var f = new Fixture(new[] { sofia.Match, varna.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { City = " Sofia, Bulgaria " }, Page());

        CollectionAssert.AreEqual(new[] { "Sofia game" }, Titles(response.ResponseData));
    }

    [TestMethod]
    [DataRow("Derby")]
    [DataRow("National")]
    [DataRow("Volleyball")]
    public async Task GetSinglePageAsync_SearchTerm_MatchesTitleVenueNameOrSportName(string term)
    {
        var d = new TestClock().Today.AddDays(2);
        var target = new MatchScenario(d, title: "Derby night", venueName: "National Arena", sportName: "Volleyball");
        var other = new MatchScenario(d, title: "Quiet game", venueName: "Small Hall", sportName: "Chess");
        var f = new Fixture(new[] { target.Match, other.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { SearchTerm = $" {term} " }, Page());

        CollectionAssert.AreEqual(new[] { "Derby night" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SkillFilter_ReturnsMatchesWhoseRangeIncludesTheSkill()
    {
        var d = new TestClock().Today.AddDays(2);
        var beginners = new MatchScenario(d, title: "Beginners", minSkill: TestData.LowestSkill, maxSkill: TestData.LowestSkill);
        var experts = new MatchScenario(d, title: "Experts", minSkill: TestData.HighestSkill, maxSkill: TestData.HighestSkill);
        var f = new Fixture(new[] { beginners.Match, experts.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { Skill = TestData.HighestSkill }, Page());

        CollectionAssert.AreEqual(new[] { "Experts" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_OnlyWithFreeSpots_HidesFullMatches()
    {
        var d = new TestClock().Today.AddDays(2);
        var full = new MatchScenario(d, title: "Full", maxPlayers: 2);
        full.AddParticipants(2, ParticipantStatus.Joined);
        var free = new MatchScenario(d, title: "Free", maxPlayers: 2);
        free.AddParticipants(1, ParticipantStatus.Joined);
        var waitlistOnly = new MatchScenario(d, title: "Waitlist only", maxPlayers: 2);
        waitlistOnly.AddParticipants(3, ParticipantStatus.Waitlisted);
        var f = new Fixture(new[] { full.Match, free.Match, waitlistOnly.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { OnlyWithFreeSpots = true }, Page());

        CollectionAssert.AreEquivalent(new[] { "Free", "Waitlist only" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SortCheapest_OrdersByPrice()
    {
        var d = new TestClock().Today.AddDays(2);
        var dear = new MatchScenario(d, title: "Dear", pricePerPlayer: 12m);
        var cheap = new MatchScenario(d.AddDays(3), title: "Cheap", pricePerPlayer: 2m);
        var middle = new MatchScenario(d.AddDays(1), title: "Middle", pricePerPlayer: 6m);
        var f = new Fixture(new[] { dear.Match, cheap.Match, middle.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { Sort = MatchSort.Cheapest }, Page());

        CollectionAssert.AreEqual(new[] { "Cheap", "Middle", "Dear" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_SortMostSpots_OrdersByFreePlacesDescending()
    {
        var d = new TestClock().Today.AddDays(2);
        var nearlyFull = new MatchScenario(d, title: "Nearly full", maxPlayers: 10);
        nearlyFull.AddParticipants(9, ParticipantStatus.Joined);
        var empty = new MatchScenario(d.AddDays(1), title: "Empty", maxPlayers: 10);
        var half = new MatchScenario(d, title: "Half", maxPlayers: 10);
        half.AddParticipants(5, ParticipantStatus.Joined);
        var f = new Fixture(new[] { nearlyFull.Match, empty.Match, half.Match });

        var response = await f.Sut.GetSinglePageAsync(
            new MatchSearchRequestData { Sort = MatchSort.MostSpots }, Page());

        CollectionAssert.AreEqual(new[] { "Empty", "Half", "Nearly full" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_DefaultSort_OrdersBySlotDateThenTime()
    {
        var d = new TestClock().Today.AddDays(2);
        var later = new MatchScenario(d.AddDays(1), new TimeOnly(8, 0), title: "Later day");
        var evening = new MatchScenario(d, new TimeOnly(21, 0), title: "Evening");
        var morning = new MatchScenario(d, new TimeOnly(9, 0), title: "Morning");
        var f = new Fixture(new[] { later.Match, evening.Match, morning.Match });

        var response = await f.Sut.GetSinglePageAsync(new MatchSearchRequestData(), Page());

        CollectionAssert.AreEqual(new[] { "Morning", "Evening", "Later day" }, Titles(response.ResponseData));
    }

    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheCardAndPaginates()
    {
        var d = new TestClock().Today.AddDays(2);
        var s = new MatchScenario(d, new TimeOnly(19, 0), MatchStatus.Confirmed, "Card", maxPlayers: 8,
            venueName: "Hall", city: "Ruse", sportName: "Futsal", pricePerPlayer: 4m);
        s.AddParticipants(3, ParticipantStatus.Joined);
        s.AddParticipant(ParticipantStatus.Waitlisted);
        var extra = new MatchScenario(d.AddDays(1), title: "Second");
        var f = new Fixture(new[] { s.Match, extra.Match });

        var first = await f.Sut.GetSinglePageAsync(new MatchSearchRequestData(), Page(1, 1));
        var second = await f.Sut.GetSinglePageAsync(new MatchSearchRequestData(), Page(2, 1));

        var card = first.ResponseData.PageItems.Single();
        Assert.AreEqual("Futsal", card.SportName);
        Assert.AreEqual("Hall", card.VenueName);
        Assert.AreEqual("Ruse", card.City);
        Assert.AreEqual(3, card.Joined);
        Assert.AreEqual(1, card.Waitlisted);
        Assert.AreEqual(8, card.MaxPlayers);
        Assert.AreEqual(4m, card.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, card.Status);
        Assert.AreEqual(2, first.ResponseData.PageInfo.TotalPages);
        CollectionAssert.AreEqual(new[] { "Second" }, Titles(second.ResponseData));
    }

    // =====================================================================
    // Options
    // =====================================================================

    [TestMethod]
    public async Task GetSportOptionsAsync_ReturnsSportsOrderedByName()
    {
        var f = new Fixture(sports: new[] { TestData.NewSport("Tennis"), TestData.NewSport("Basketball") });

        var response = await f.Sut.GetSportOptionsAsync();

        CollectionAssert.AreEqual(
            new[] { "Basketball", "Tennis" },
            response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetCourtOptionsAsync_ReturnsCourtsOrderedByNameWithTheirSportIds()
    {
        var football = TestData.NewSport("Football");
        var tennis = TestData.NewSport("Tennis");
        var multi = TestData.NewCourt("B Court", 12, football, tennis);
        var single = TestData.NewCourt("A Court", 4, tennis);
        var f = new Fixture(courts: new[] { multi, single });

        var response = await f.Sut.GetCourtOptionsAsync();

        var options = response.ResponseData;
        CollectionAssert.AreEqual(new[] { "A Court", "B Court" }, options.Select(x => x.Name).ToList());
        Assert.AreEqual(4, options[0].Capacity);
        CollectionAssert.AreEquivalent(new[] { football.Id, tennis.Id }, options[1].SportIds.ToList());
    }

    [TestMethod]
    public async Task GetVenueOptionsAsync_ReturnsFreeUndeletedSlotsFromTheMinimumLeadTime()
    {
        var f = new Fixture();
        var unlocked = f.FirstUnlockedDate;
        var tooSoon = TestData.NewVenue(unlocked.AddDays(-1), "Too soon");
        var firstOk = TestData.NewVenue(unlocked, "First ok", startsAt: new TimeOnly(9, 0));
        var later = TestData.NewVenue(unlocked.AddDays(4), "Later");
        var deleted = TestData.NewVenue(unlocked.AddDays(2), "Deleted", isDeleted: true);
        var booked = new MatchScenario(unlocked.AddDays(2), venueName: "Booked").Venue;
        var sut = new Fixture(venues: new[] { later, tooSoon, firstOk, deleted, booked });

        var response = await sut.Sut.GetVenueOptionsAsync(null);

        CollectionAssert.AreEqual(
            new[] { "First ok", "Later" },
            response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetVenueOptionsAsync_FromDateBeyondTheMinimum_IsUsed()
    {
        var f = new Fixture();
        var unlocked = f.FirstUnlockedDate;
        var near = TestData.NewVenue(unlocked.AddDays(1), "Near");
        var far = TestData.NewVenue(unlocked.AddDays(10), "Far");
        var sut = new Fixture(venues: new[] { near, far });

        var response = await sut.Sut.GetVenueOptionsAsync(unlocked.AddDays(5));

        CollectionAssert.AreEqual(new[] { "Far" }, response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetVenueOptionsAsync_FromDateBelowTheMinimum_IsIgnored()
    {
        var f = new Fixture();
        var unlocked = f.FirstUnlockedDate;
        var tooSoon = TestData.NewVenue(unlocked.AddDays(-2), "Too soon");
        var ok = TestData.NewVenue(unlocked, "Ok");
        var sut = new Fixture(venues: new[] { tooSoon, ok });

        var response = await sut.Sut.GetVenueOptionsAsync(unlocked.AddDays(-5));

        CollectionAssert.AreEqual(new[] { "Ok" }, response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetOptionsAsync_CombinesSportsCourtsAndVenues()
    {
        var f = new Fixture();
        var sport = TestData.NewSport("Football");
        var court = TestData.NewCourt("Court 1", 10, sport);
        var venue = TestData.NewVenue(f.FirstUnlockedDate.AddDays(1));
        var sut = new Fixture(sports: new[] { sport }, courts: new[] { court }, venues: new[] { venue });

        var response = await sut.Sut.GetOptionsAsync(null);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(1, response.ResponseData.SportOptions.Count);
        Assert.AreEqual(1, response.ResponseData.CourtOptions.Count);
        Assert.AreEqual(1, response.ResponseData.VenueOptions.Count);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_CombinesPageAndOptions()
    {
        var clock = new TestClock();
        var s = new MatchScenario(clock.Today.AddDays(2), title: "Game");
        var f = new Fixture(s);

        var response = await f.Sut.GetMainResponseModelAsync(new MatchSearchRequestData(), Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(1, response.ResponseData.Page.PageItems.Count);
        Assert.AreEqual(1, response.ResponseData.Options.SportOptions.Count);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_InvalidSearch_ReturnsInvalidInput()
    {
        var f = new Fixture();

        var response = await f.Sut.GetMainResponseModelAsync(
            new MatchSearchRequestData { City = new string('x', MatchRules.CityMaxLength + 1) }, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenPageFails_ReturnsThePageErrors()
    {
        var f = new Fixture();

        var response = await f.Sut.GetMainResponseModelAsync(
            new MatchSearchRequestData { SportId = Guid.NewGuid() }, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.InvalidSport, response);
        ResponseAssert.HasErrorOnMember(nameof(MatchSearchRequestData.SportId), response);
    }

    // =====================================================================
    // GetDetailsAsync
    // =====================================================================

    [TestMethod]
    public async Task GetDetailsAsync_UnknownMatch_ReturnsNotFound()
    {
        var f = new Fixture(EditableMatch());

        var response = await f.Sut.GetDetailsAsync(Guid.NewGuid(), null, false);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetDetailsAsync_DeletedMatch_ReturnsNotFound()
    {
        var s = EditableMatch();
        s.Match.IsDeleted = true;
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, null, false);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetDetailsAsync_MapsTheMatchAndItsActiveParticipants()
    {
        var s = EditableMatch(MatchStatus.Confirmed);
        s.Organiser.ReliabilityScore = 77;
        var joined = s.AddParticipant(ParticipantStatus.Joined, TestData.NewUser("Joined one", "Varna"), new DateTime(2026, 11, 1));
        var waiting = s.AddParticipant(ParticipantStatus.Waitlisted, TestData.NewUser("Waiting one"), new DateTime(2026, 11, 2));
        s.AddParticipant(ParticipantStatus.Cancelled, TestData.NewUser("Left"));
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, null, false);

        ResponseAssert.Succeeded(response);
        var d = response.ResponseData;
        Assert.AreEqual(s.Match.Title, d.Title);
        Assert.AreEqual(MatchStatus.Confirmed, d.Status);
        Assert.AreEqual("Organiser", d.OrganiserName);
        Assert.AreEqual(77, d.OrganiserReliability);
        Assert.AreEqual(s.Sport.Name, d.SportName);
        Assert.AreEqual(s.Court.Name, d.CourtName);
        Assert.AreEqual(s.Venue.Name, d.VenueName);
        Assert.AreEqual(1, d.Joined);
        Assert.AreEqual(1, d.Waitlisted);
        CollectionAssert.AreEqual(
            new[] { joined.UserId, waiting.UserId },
            d.Participants.Select(x => x.UserId).ToList());
    }

    [TestMethod]
    public async Task GetDetailsAsync_AnonymousVisitor_CanOnlyView()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, null, false);

        var d = response.ResponseData;
        Assert.IsFalse(d.CanJoin);
        Assert.IsFalse(d.CanLeave);
        Assert.IsFalse(d.CanManage);
        Assert.IsFalse(d.CanTakeAttendance);
        Assert.IsFalse(d.CanRate);
        Assert.IsNull(d.CurrentUserStatus);
    }

    [TestMethod]
    public async Task GetDetailsAsync_LoggedInNonParticipant_CanJoin()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, Guid.NewGuid(), false);

        Assert.IsTrue(response.ResponseData.CanJoin);
        Assert.IsFalse(response.ResponseData.CanLeave);
        Assert.IsFalse(response.ResponseData.CanManage);
    }

    [TestMethod]
    public async Task GetDetailsAsync_JoinedPlayer_CanLeaveButNotJoin()
    {
        var s = EditableMatch();
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, p.UserId, false);

        Assert.AreEqual(ParticipantStatus.Joined, response.ResponseData.CurrentUserStatus);
        Assert.IsTrue(response.ResponseData.CanLeave);
        Assert.IsFalse(response.ResponseData.CanJoin);
    }

    [TestMethod]
    public async Task GetDetailsAsync_Organiser_CanManageButNotLeave()
    {
        var s = EditableMatch();
        s.AddParticipant(ParticipantStatus.Joined, s.Organiser);
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, s.Organiser.Id, false);

        Assert.IsTrue(response.ResponseData.CanManage);
        Assert.IsFalse(response.ResponseData.CanLeave);
    }

    [TestMethod]
    public async Task GetDetailsAsync_Administrator_CanManage()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetDetailsAsync(s.Match.Id, Guid.NewGuid(), true);

        Assert.IsTrue(response.ResponseData.CanManage);
    }

    [TestMethod]
    public async Task GetDetailsAsync_WhenTheBookingIsTimeLocked_NobodyCanJoinLeaveOrManage()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead - 1));
        var p = s.AddParticipant(ParticipantStatus.Joined);
        var f = new Fixture(s);

        var joined = await f.Sut.GetDetailsAsync(s.Match.Id, p.UserId, false);
        var outsider = await f.Sut.GetDetailsAsync(s.Match.Id, Guid.NewGuid(), false);
        var organiser = await f.Sut.GetDetailsAsync(s.Match.Id, s.Organiser.Id, false);

        Assert.IsFalse(joined.ResponseData.CanLeave);
        Assert.IsFalse(outsider.ResponseData.CanJoin);
        Assert.IsFalse(organiser.ResponseData.CanManage);
    }

    [TestMethod]
    public async Task GetDetailsAsync_EndedMatch_OrganiserCanTakeAttendance()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(-1), status: MatchStatus.Confirmed);
        var f = new Fixture(s);

        var organiser = await f.Sut.GetDetailsAsync(s.Match.Id, s.Organiser.Id, false);
        var outsider = await f.Sut.GetDetailsAsync(s.Match.Id, Guid.NewGuid(), false);

        Assert.IsTrue(organiser.ResponseData.CanTakeAttendance);
        Assert.IsFalse(outsider.ResponseData.CanTakeAttendance);
    }

    [TestMethod]
    public async Task GetDetailsAsync_CompletedMatch_AttendedPlayerCanRate()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(-1), status: MatchStatus.Completed);
        var attended = s.AddParticipant(ParticipantStatus.Attended);
        var noShow = s.AddParticipant(ParticipantStatus.NoShow);
        var f = new Fixture(s);

        var asAttended = await f.Sut.GetDetailsAsync(s.Match.Id, attended.UserId, false);
        var asNoShow = await f.Sut.GetDetailsAsync(s.Match.Id, noShow.UserId, false);

        Assert.IsTrue(asAttended.ResponseData.CanRate);
        Assert.IsFalse(asNoShow.ResponseData.CanRate);
        Assert.IsFalse(asAttended.ResponseData.CanTakeAttendance);
    }

    // =====================================================================
    // GetForEditAsync / GetEditDisplayDataAsync
    // =====================================================================

    [TestMethod]
    public async Task GetForEditAsync_UnknownOrDeletedMatch_ReturnsNotFound()
    {
        var s = EditableMatch();
        var deleted = EditableMatch();
        deleted.Match.IsDeleted = true;
        var f = new Fixture(new[] { s.Match, deleted.Match });

        var unknown = await f.Sut.GetForEditAsync(Guid.NewGuid(), s.Organiser.Id, false);
        var deletedResponse = await f.Sut.GetForEditAsync(deleted.Match.Id, deleted.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, unknown);
        ResponseAssert.HasStatus(ServiceStatus.NotFound, deletedResponse);
    }

    [TestMethod]
    public async Task GetForEditAsync_NeitherOrganiserNorAdministrator_ReturnsForbidden()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetForEditAsync(s.Match.Id, Guid.NewGuid(), false);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
    }

    [TestMethod]
    public async Task GetForEditAsync_Organiser_ReceivesTheEditModel()
    {
        var s = EditableMatch();
        s.AddParticipants(2, ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.GetForEditAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.Succeeded(response);
        var model = response.ResponseData;
        Assert.AreEqual(s.Match.Id, model.Id);
        Assert.AreEqual(s.Match.Title, model.Title);
        Assert.AreEqual(s.Match.MaxPlayers, model.MaxPlayers);
        CollectionAssert.AreEqual(s.Match.RowVersion, model.RowVersion);
        Assert.AreEqual(2, model.EditDisplayDataResponseModel.JoinedCount);
        Assert.AreEqual(s.Court.Capacity, model.EditDisplayDataResponseModel.CourtCapacity);
    }

    [TestMethod]
    public async Task GetForEditAsync_Administrator_IsAllowed()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetForEditAsync(s.Match.Id, Guid.NewGuid(), true);

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task GetForEditAsync_TimeLockedMatch_ReturnsTimeLockedWithTheModel()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead - 1));
        var f = new Fixture(s);

        var response = await f.Sut.GetForEditAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.TimeLocked, response);
        Assert.AreEqual(s.Match.Id, response.ResponseData.Id);
    }

    [TestMethod]
    public async Task GetForEditAsync_CancelledMatch_ReturnsTimeLocked()
    {
        var s = EditableMatch(MatchStatus.Cancelled);
        var f = new Fixture(s);

        var response = await f.Sut.GetForEditAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.TimeLocked, response);
    }

    [TestMethod]
    public async Task GetEditDisplayDataAsync_ChecksExistenceAndAccess()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var unknown = await f.Sut.GetEditDisplayDataAsync(Guid.NewGuid(), s.Organiser.Id, false);
        var forbidden = await f.Sut.GetEditDisplayDataAsync(s.Match.Id, Guid.NewGuid(), false);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, unknown);
        ResponseAssert.HasStatus(ServiceStatus.Forbidden, forbidden);
    }

    [TestMethod]
    public async Task GetEditDisplayDataAsync_ReturnsTheDataEvenWhenTheMatchIsLocked()
    {
        var s = new MatchScenario(new TestClock().Today, venueName: "Hall 9", city: "Burgas");
        var f = new Fixture(s);

        var response = await f.Sut.GetEditDisplayDataAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual("Hall 9", response.ResponseData.VenueName);
        Assert.AreEqual("Burgas", response.ResponseData.City);
    }

    // =====================================================================
    // UpdateAsync
    // =====================================================================

    [TestMethod]
    public async Task UpdateAsync_InvalidRequest_ReturnsInvalidInput()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        var request = UpdateRequest(s);
        request.Title = string.Empty;

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_MinimumPlayersAboveMaximum_ReturnsInvalidInput()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        var request = UpdateRequest(s);
        request.MinPlayers = request.MaxPlayers + 1;

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task UpdateAsync_UnknownMatch_ReturnsNotFound()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        var request = UpdateRequest(s);
        request.MatchId = Guid.NewGuid();

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task UpdateAsync_NeitherOrganiserNorAdministrator_ReturnsForbidden()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.UpdateAsync(UpdateRequest(s, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_TimeLockedMatch_ReturnsTimeLockedWithTheMatchId()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead - 1), courtCapacity: MatchRules.PlayersMaxLimit);
        var f = new Fixture(s);

        var response = await f.Sut.UpdateAsync(UpdateRequest(s));

        ResponseAssert.HasStatus(ServiceStatus.TimeLocked, response);
        Assert.AreEqual(s.Match.Id, response.ResponseData);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_MaximumBelowTheNumberOfJoinedPlayers_ReturnsFailureOnTheMaxPlayersMember()
    {
        var s = EditableMatch();
        var request = UpdateRequest(s);
        s.AddParticipants(request.MaxPlayers + 1, ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(
            string.Format(MatchMessages.MaxPlayersBelowJoinedFormat, request.MaxPlayers + 1), response);
        ResponseAssert.HasErrorOnMember(nameof(MatchUpdateRequestData.MaxPlayers), response);
    }

    [TestMethod]
    public async Task UpdateAsync_MaximumAboveTheCourtCapacity_ReturnsFailureOnTheMaxPlayersMember()
    {
        var request = UpdateRequest(EditableMatch());
        var s = new MatchScenario(
            new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead + 5),
            courtCapacity: request.MaxPlayers - 1);
        request.MatchId = s.Match.Id;
        request.UserId = s.Organiser.Id;
        var f = new Fixture(s);

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(string.Format(MatchMessages.CourtCapacityFormat, request.MaxPlayers - 1), response);
        ResponseAssert.HasErrorOnMember(nameof(MatchUpdateRequestData.MaxPlayers), response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_ValidRequest_AppliesChangesUsesTheSubmittedRowVersionAndSaves()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        var request = UpdateRequest(s);

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(s.Match.Id, response.ResponseData);
        Assert.AreEqual("Renamed game", s.Match.Title);
        Assert.AreEqual(request.Description, s.Match.Description);
        Assert.AreEqual(request.DurationMinutes, s.Match.DurationMinutes);
        Assert.AreEqual(request.MinPlayers, s.Match.MinPlayers);
        Assert.AreEqual(request.MaxPlayers, s.Match.MaxPlayers);
        Assert.AreEqual(request.PricePerPlayer, s.Match.PricePerPlayer);
        f.Matches.VerifyOriginalValueSet(request.RowVersion);
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_AdministratorCanUpdateSomeoneElsesMatch()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.UpdateAsync(UpdateRequest(s, Guid.NewGuid(), isAdmin: true));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task UpdateAsync_WhenSomeoneElseChangedTheMatch_ReturnsConflict()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        f.Matches.ThrowOnSave(new DbUpdateConcurrencyException("stale row version"));

        var response = await f.Sut.UpdateAsync(UpdateRequest(s));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
    }

    // =====================================================================
    // CreateAsync
    // =====================================================================

    [TestMethod]
    public async Task CreateAsync_InvalidRequest_ReturnsInvalidInput()
    {
        var s = EditableMatch();
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(s);
        var request = CreateRequest(s, venue);
        request.Title = string.Empty;

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Matches.Added.Count);
    }

    [TestMethod]
    public async Task CreateAsync_UnknownSport_ReturnsFailureOnTheSportMember()
    {
        var s = EditableMatch();
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(sports: Array.Empty<Sport>(), courts: new[] { s.Court }, venues: new[] { venue });

        var response = await f.Sut.CreateAsync(CreateRequest(s, venue));

        ResponseAssert.HasError(ValidationMessages.InvalidSport, response);
        ResponseAssert.HasErrorOnMember(nameof(MatchCreateRequestData.SportId), response);
    }

    [TestMethod]
    public async Task CreateAsync_UnknownCourt_ReturnsFailureOnTheCourtMember()
    {
        var s = EditableMatch();
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(sports: new[] { s.Sport }, courts: Array.Empty<Court>(), venues: new[] { venue });

        var response = await f.Sut.CreateAsync(CreateRequest(s, venue));

        ResponseAssert.HasError(MatchMessages.InvalidCourt, response);
        ResponseAssert.HasErrorOnMember(nameof(MatchCreateRequestData.CourtId), response);
    }

    [TestMethod]
    public async Task CreateAsync_CourtThatDoesNotHostTheSport_ReturnsFailure()
    {
        var s = EditableMatch();
        var otherSport = TestData.NewSport("Chess");
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(sports: new[] { s.Sport, otherSport }, courts: new[] { s.Court }, venues: new[] { venue });
        var request = CreateRequest(s, venue);
        request.SportId = otherSport.Id;

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasError(MatchMessages.CourtSportMismatch, response);
        ResponseAssert.HasErrorOnMember(nameof(MatchCreateRequestData.CourtId), response);
    }

    [TestMethod]
    public async Task CreateAsync_MoreThanTheCourtCapacity_ReturnsFailureOnTheMaxPlayersMember()
    {
        var request0 = CreateRequest(EditableMatch(), TestData.NewVenue(new TestClock().Today));
        var sport = TestData.NewSport();
        var court = TestData.NewCourt("Tiny", request0.MaxPlayers - 1, sport);
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(sports: new[] { sport }, courts: new[] { court }, venues: new[] { venue });
        var request = new MatchCreateRequestData
        {
            OrganiserId = Guid.NewGuid(), SportId = sport.Id, CourtId = court.Id, VenueId = venue.Id
        };
        FillValid(request);

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasError(string.Format(MatchMessages.CourtCapacityFormat, court.Capacity), response);
        ResponseAssert.HasErrorOnMember(nameof(MatchCreateRequestData.MaxPlayers), response);
    }

    [TestMethod]
    public async Task CreateAsync_UnknownOrDeletedSlot_ReturnsFailureOnTheVenueMember()
    {
        var s = EditableMatch();
        var deleted = TestData.NewVenue(new TestClock().Today.AddDays(10), isDeleted: true);
        var f = new Fixture(sports: new[] { s.Sport }, courts: new[] { s.Court }, venues: new[] { deleted });

        var unknown = await f.Sut.CreateAsync(CreateRequest(s, TestData.NewVenue(new TestClock().Today.AddDays(10))));
        var deletedResponse = await f.Sut.CreateAsync(CreateRequest(s, deleted));

        foreach (var response in new[] { unknown, deletedResponse })
        {
            ResponseAssert.HasError(MatchMessages.InvalidSlot, response);
            ResponseAssert.HasErrorOnMember(nameof(MatchCreateRequestData.VenueId), response);
        }
    }

    [TestMethod]
    public async Task CreateAsync_SlotAlreadyBooked_ReturnsFailure()
    {
        var s = EditableMatch();
        var booked = new MatchScenario(new TestClock().Today.AddDays(10)).Venue;
        var f = new Fixture(sports: new[] { s.Sport }, courts: new[] { s.Court }, venues: new[] { booked });

        var response = await f.Sut.CreateAsync(CreateRequest(s, booked));

        ResponseAssert.HasError(MatchMessages.SlotTaken, response);
        Assert.AreEqual(0, f.Matches.Added.Count);
    }

    [TestMethod]
    public async Task CreateAsync_SlotTooCloseOrInThePast_ReturnsFailure()
    {
        var s = EditableMatch();
        var clock = new TestClock();
        var tooClose = TestData.NewVenue(clock.Today.AddDays(MatchBookingRules.MinDaysAhead - 1));
        var f = new Fixture(sports: new[] { s.Sport }, courts: new[] { s.Court }, venues: new[] { tooClose });

        var response = await f.Sut.CreateAsync(CreateRequest(s, tooClose));

        ResponseAssert.HasError(MatchMessages.SlotTooCloseOrPast, response);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_SlotOnTheFirstUnlockedDate_IsAccepted()
    {
        var s = EditableMatch();
        var clock = new TestClock();
        var venue = TestData.NewVenue(clock.Today.AddDays(MatchBookingRules.MinDaysAhead));
        var f = new Fixture(sports: new[] { s.Sport }, courts: new[] { s.Court }, venues: new[] { venue });

        var response = await f.Sut.CreateAsync(CreateRequest(s, venue));

        ResponseAssert.Succeeded(response);
    }

    [TestMethod]
    public async Task CreateAsync_ValidRequest_AddsAnOpenMatchWithTheOrganiserJoinedAndSaves()
    {
        var s = EditableMatch();
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(sports: new[] { s.Sport }, courts: new[] { s.Court }, venues: new[] { venue });
        var request = CreateRequest(s, venue, "  Evening game ");

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.Succeeded(response);
        var match = f.Matches.Added.Single();
        Assert.AreEqual(response.ResponseData, match.Id);
        Assert.AreEqual("Evening game", match.Title);
        Assert.AreEqual(MatchStatus.Open, match.Status);
        Assert.IsFalse(match.IsDeleted);
        Assert.AreEqual(request.OrganiserId, match.OrganiserId);
        Assert.AreEqual(request.MaxPlayers, match.MaxPlayers);
        Assert.AreEqual(s.Sport.Id, match.Event!.SportId);
        Assert.AreEqual(s.Court.Id, match.Event.CourtId);
        Assert.AreEqual(venue.Id, match.Event.VenueId);

        var organiser = match.Participants.Single();
        Assert.AreEqual(request.OrganiserId, organiser.UserId);
        Assert.AreEqual(ParticipantStatus.Joined, organiser.Status);
        Assert.AreEqual(f.Clock.Now, organiser.JoinedOn);
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_WhenTheSlotIsTakenConcurrently_ReturnsConflict()
    {
        var s = EditableMatch();
        var venue = TestData.NewVenue(new TestClock().Today.AddDays(10));
        var f = new Fixture(sports: new[] { s.Sport }, courts: new[] { s.Court }, venues: new[] { venue });
        f.Matches.ThrowOnSave(new DbUpdateException("unique slot index"));

        var response = await f.Sut.CreateAsync(CreateRequest(s, venue));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(MatchMessages.SlotJustTaken, response);
    }

    // =====================================================================
    // GetForCancelAsync
    // =====================================================================

    [TestMethod]
    public async Task GetForCancelAsync_UnknownMatch_ReturnsNotFound()
    {
        var f = new Fixture(EditableMatch());

        var response = await f.Sut.GetForCancelAsync(Guid.NewGuid(), Guid.NewGuid(), true);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetForCancelAsync_NeitherOrganiserNorAdministrator_ReturnsForbidden()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.GetForCancelAsync(s.Match.Id, Guid.NewGuid(), false);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    [DataRow(MatchStatus.Completed)]
    public async Task GetForCancelAsync_MatchThatIsNotOpenOrConfirmed_ReturnsForbidden(MatchStatus status)
    {
        var s = EditableMatch(status);
        var f = new Fixture(s);

        var response = await f.Sut.GetForCancelAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
    }

    [TestMethod]
    public async Task GetForCancelAsync_OpenMatch_ReturnsTheSummaryWithJoinedCount()
    {
        var s = EditableMatch(MatchStatus.Confirmed);
        s.AddParticipants(3, ParticipantStatus.Joined);
        s.AddParticipant(ParticipantStatus.Waitlisted);
        var f = new Fixture(s);

        var response = await f.Sut.GetForCancelAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(s.Match.Title, response.ResponseData.Title);
        Assert.AreEqual(s.Venue.Name, response.ResponseData.VenueName);
        Assert.AreEqual(s.Venue.Date, response.ResponseData.Date);
        Assert.AreEqual(s.Venue.StartsAt, response.ResponseData.StartsAt);
        Assert.AreEqual(3, response.ResponseData.JoinedCount);
    }

    [TestMethod]
    public async Task GetForCancelAsync_TimeLockedMatch_ReturnsTimeLockedWithTheSummary()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead - 1));
        s.AddParticipants(2, ParticipantStatus.Joined);
        var f = new Fixture(s);

        var response = await f.Sut.GetForCancelAsync(s.Match.Id, s.Organiser.Id, false);

        ResponseAssert.HasStatus(ServiceStatus.TimeLocked, response);
        Assert.AreEqual(2, response.ResponseData.JoinedCount);
    }

    // =====================================================================
    // CancelAsync
    // =====================================================================

    [TestMethod]
    public async Task CancelAsync_ReasonMissing_ReturnsInvalidInput()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s, reason: "   "));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(MatchStatus.Open, s.Match.Status);
        Assert.AreEqual(0, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task CancelAsync_UnknownMatch_ReturnsNotFound()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        var request = CancelRequest(s);
        request.MatchId = Guid.NewGuid();

        var response = await f.Sut.CancelAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task CancelAsync_NeitherOrganiserNorAdministrator_ReturnsForbidden()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s, Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.Forbidden, response);
        Assert.AreEqual(MatchStatus.Open, s.Match.Status);
    }

    [TestMethod]
    public async Task CancelAsync_TimeLockedMatch_ReturnsTimeLockedWithTheMatchId()
    {
        var s = new MatchScenario(new TestClock().Today.AddDays(MatchBookingRules.MinDaysAhead - 1));
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s));

        ResponseAssert.HasStatus(ServiceStatus.TimeLocked, response);
        Assert.AreEqual(s.Match.Id, response.ResponseData);
        Assert.AreEqual(MatchStatus.Open, s.Match.Status);
    }

    [TestMethod]
    [DataRow(MatchStatus.Cancelled)]
    [DataRow(MatchStatus.Completed)]
    public async Task CancelAsync_MatchThatIsNotOpenOrConfirmed_ReturnsConflict(MatchStatus status)
    {
        var s = EditableMatch(status);
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(MatchMessages.NotChangeable, response);
    }

    [TestMethod]
    public async Task CancelAsync_ValidRequest_CancelsTheMatchAndNotifiesEveryoneExceptTheCanceller()
    {
        var s = EditableMatch(MatchStatus.Confirmed);
        var organiserEntry = s.AddParticipant(ParticipantStatus.Joined, s.Organiser);
        var joined = s.AddParticipant(ParticipantStatus.Joined);
        var waiting = s.AddParticipant(ParticipantStatus.Waitlisted);
        s.AddParticipant(ParticipantStatus.Cancelled);
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(s.Match.Id, response.ResponseData);
        Assert.AreEqual(MatchStatus.Cancelled, s.Match.Status);
        Assert.AreEqual("Heavy rain is forecast for the evening", s.Match.CancelReason);

        CollectionAssert.AreEquivalent(
            new[] { joined.UserId, waiting.UserId },
            f.Notifications.Added.Select(x => x.UserId).ToList());
        Assert.IsFalse(f.Notifications.Added.Any(x => x.UserId == organiserEntry.UserId));
        Assert.IsTrue(f.Notifications.Added.All(x =>
            x.Type == NotificationType.MatchCancelled
            && x.MatchId == s.Match.Id
            && x.CreatedOn == f.Clock.Now
            && x.Message == string.Format(
                MatchMessages.CancelledNotificationFormat, s.Match.Title, "Heavy rain is forecast for the evening")));
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task CancelAsync_MatchWithoutOtherPlayers_SavesWithoutNotifications()
    {
        var s = EditableMatch();
        s.AddParticipant(ParticipantStatus.Joined, s.Organiser);
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Notifications.Added.Count);
        Assert.AreEqual(1, f.Matches.SaveCount);
    }

    [TestMethod]
    public async Task CancelAsync_AdministratorCanCancelSomeoneElsesMatch()
    {
        var s = EditableMatch();
        var f = new Fixture(s);

        var response = await f.Sut.CancelAsync(CancelRequest(s, Guid.NewGuid(), isAdmin: true));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(MatchStatus.Cancelled, s.Match.Status);
    }

    [TestMethod]
    public async Task CancelAsync_WhenTheMatchWasChangedConcurrently_ReturnsConflict()
    {
        var s = EditableMatch();
        var f = new Fixture(s);
        f.Matches.ThrowOnSave(new DbUpdateConcurrencyException("row changed"));

        var response = await f.Sut.CancelAsync(CancelRequest(s));

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
    }
}
