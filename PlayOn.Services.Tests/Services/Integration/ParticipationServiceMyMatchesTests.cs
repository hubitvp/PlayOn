using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for ParticipationServiceMyMatchesTests.</summary>
[TestClass]
public sealed class ParticipationServiceMyMatchesTests : PlayOnServiceTest
{
    private readonly ApplicationUser Player = TestData.NewUser("Player");
    private readonly ApplicationUser Organiser = TestData.NewUser("Organiser");
    private static DateOnly FutureDate => TestData.Today.AddDays(10);

    private static async Task<(PlayOnDbContext DbContext, IParticipationService ParticipationService)> CreateServicesAsync(IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        return (dbContext, serviceProvider.GetRequiredService<IParticipationService>());
    }

    private Match AddMatch(PlayOnDbContext dbContext, DateOnly? date = null, TimeOnly? startsAt = null,
        MatchStatus status = MatchStatus.Open, ApplicationUser? organiser = null, Sport? sport = null, Court? court = null,
        string? title = null, string city = "Sofia", string? venueName = null, int minPlayers = 2, int maxPlayers = 4,
        SkillLevel minSkill = SkillLevel.Beginner, SkillLevel maxSkill = SkillLevel.Advanced, int durationMinutes = 60,
        decimal pricePerPlayer = 10m, bool matchDeleted = false, bool venueDeleted = false)
    {
        sport ??= TestData.NewSport();
        court ??= TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(date ?? TestData.Today.AddDays(10), startsAt, venueName, city, isDeleted: venueDeleted);
        var match = TestData.NewMatch(organiser ?? Organiser, sport, court, venue, title, status, minPlayers, maxPlayers,
            minSkill, maxSkill, durationMinutes, pricePerPlayer, matchDeleted);
        dbContext.Matches.Add(match);
        return match;
    }

    private Match AddPlayerMatch(PlayOnDbContext dbContext, ApplicationUser player, ParticipantStatus status,
        DateOnly? date = null, TimeOnly? startsAt = null, MatchStatus matchStatus = MatchStatus.Open,
        bool deleted = false, DateTime? joinedOn = null)
    {
        var match = AddMatch(dbContext, date ?? FutureDate, startsAt, matchStatus, matchDeleted: deleted);
        TestData.AddParticipant(match, player, status, joinedOn: joinedOn);
        dbContext.SaveChanges();
        return match;
    }

    private List<MatchParticipant> AddParticipants(PlayOnDbContext dbContext, Match match, ParticipantStatus status, int count)
    {
        return Enumerable.Range(0, count)
            .Select(_ => TestData.AddParticipant(match, TestData.NewUser(), status))
            .ToList();
    }

    private static async Task<List<Guid>> TabAsync(IParticipationService participationService, MyMatchesTab tab, ApplicationUser user)
    {
        var response = await participationService.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = user.Id, Tab = tab }, new PageRequestData());
        ResponseAssert.IsSuccess(response);
        return response.ResponseData.PageItems.Select(x => x.Id).ToList();
    }

    // ---------------- guards ----------------

    /// <summary>Verifies GetSinglePageAsync NullArguments Throw behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NullArguments_Throw()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => participationService.GetSinglePageAsync(null!, new PageRequestData()));
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => participationService.GetSinglePageAsync(new MyMatchesRequestData { UserId = Player.Id }, null!));
    }

    /// <summary>Verifies GetSinglePageAsync UndefinedTab IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_UndefinedTab_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await participationService.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Player.Id, Tab = (MyMatchesTab)99 }, new PageRequestData());

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies GetSinglePageAsync NoParticipations ReturnsAnEmptyPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_NoParticipations_ReturnsAnEmptyPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        CollectionAssert.AreEqual(Array.Empty<Guid>(), await TabAsync(participationService, MyMatchesTab.Upcoming, Player));
    }

    // ---------------- upcoming ----------------

    /// <summary>Verifies UpcomingTab ShowsJoinedMatchesThatHaveNotStarted SoonestFirst behavior.</summary>
    [TestMethod]
    public async Task UpcomingTab_ShowsJoinedMatchesThatHaveNotStarted_SoonestFirst()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var later = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(9));
        var sooner = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(2), new TimeOnly(19, 0));
        var soonerEarlier = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(2), new TimeOnly(9, 0));

        CollectionAssert.AreEqual(
            new[] { soonerEarlier.Id, sooner.Id, later.Id },
            await TabAsync(participationService, MyMatchesTab.Upcoming, Player));
    }

    /// <summary>Verifies UpcomingTab LeavesOutEverythingElse behavior.</summary>
    [TestMethod]
    public async Task UpcomingTab_LeavesOutEverythingElse()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var upcoming = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Waitlisted);                              // waiting list tab
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Cancelled);                               // left
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, matchStatus: MatchStatus.Cancelled);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, deleted: true);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(-2));      // already played
        var someoneElses = AddMatch(dbContext, FutureDate);
        TestData.AddParticipant(someoneElses, TestData.NewUser(), ParticipantStatus.Joined);
        dbContext.SaveChanges();

        CollectionAssert.AreEqual(new[] { upcoming.Id }, await TabAsync(participationService, MyMatchesTab.Upcoming, Player));
    }

    /// <summary>Verifies UpcomingTab MatchLaterToday IsIncluded AndOneThatStartedIsNot behavior.</summary>
    [TestMethod]
    public async Task UpcomingTab_MatchLaterToday_IsIncluded_AndOneThatStartedIsNot()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var later = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today, new TimeOnly(12, 0)); // starts exactly now
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today, new TimeOnly(11, 59));

        CollectionAssert.AreEqual(new[] { later.Id }, await TabAsync(participationService, MyMatchesTab.Upcoming, Player));
    }

    // ---------------- waiting list ----------------

    /// <summary>Verifies WaitlistTab ShowsOnlyUpcomingMatchesTheUserIsWaitingFor behavior.</summary>
    [TestMethod]
    public async Task WaitlistTab_ShowsOnlyUpcomingMatchesTheUserIsWaitingFor()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var waiting = AddPlayerMatch(dbContext, Player, ParticipantStatus.Waitlisted);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Waitlisted, TestData.Today.AddDays(-1));
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Waitlisted, matchStatus: MatchStatus.Cancelled);

        CollectionAssert.AreEqual(new[] { waiting.Id }, await TabAsync(participationService, MyMatchesTab.Waitlist, Player));
    }

    // ---------------- past ----------------

    /// <summary>Verifies PastTab ShowsPlayedMatches NewestFirst behavior.</summary>
    [TestMethod]
    public async Task PastTab_ShowsPlayedMatches_NewestFirst()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var oldest = AddPlayerMatch(dbContext, Player, ParticipantStatus.Attended, TestData.Today.AddDays(-9));
        var noShow = AddPlayerMatch(dbContext, Player, ParticipantStatus.NoShow, TestData.Today.AddDays(-5));
        var notClosedYet = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(-2)); // attendance not taken yet
        var startedToday = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today, new TimeOnly(11, 0));

        CollectionAssert.AreEqual(
            new[] { startedToday.Id, notClosedYet.Id, noShow.Id, oldest.Id },
            await TabAsync(participationService, MyMatchesTab.Past, Player));
    }

    /// <summary>Verifies PastTab LeavesOutUpcomingCancelledAndDeletedMatches behavior.</summary>
    [TestMethod]
    public async Task PastTab_LeavesOutUpcomingCancelledAndDeletedMatches()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined);                                                         // upcoming
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Waitlisted, TestData.Today.AddDays(-3));                        // never got a place
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Attended, TestData.Today.AddDays(-3), matchStatus: MatchStatus.Cancelled);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Attended, TestData.Today.AddDays(-3), deleted: true);
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Cancelled, TestData.Today.AddDays(-3));

        CollectionAssert.AreEqual(Array.Empty<Guid>(), await TabAsync(participationService, MyMatchesTab.Past, Player));
    }

    // ---------------- cancelled ----------------

    /// <summary>Verifies CancelledTab ShowsMatchesTheUserLeftAndMatchesThatWereCancelled behavior.</summary>
    [TestMethod]
    public async Task CancelledTab_ShowsMatchesTheUserLeftAndMatchesThatWereCancelled()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var left = AddPlayerMatch(dbContext, Player, ParticipantStatus.Cancelled, TestData.Today.AddDays(3));
        var matchCancelled = AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(6), matchStatus: MatchStatus.Cancelled);
        var leftLater = AddPlayerMatch(dbContext, Player, ParticipantStatus.Cancelled, TestData.Today.AddDays(8));
        AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined);

        CollectionAssert.AreEqual(
            new[] { leftLater.Id, matchCancelled.Id, left.Id },
            await TabAsync(participationService, MyMatchesTab.Cancelled, Player));
    }

    // ---------------- mapping, positions, paging ----------------

    /// <summary>Verifies GetSinglePageAsync MapsTheMatch behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MapsTheMatch()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle);
        var match = AddMatch(dbContext, TestData.Today.AddDays(4), new TimeOnly(19, 30), sport: sport, title: "Padel night", city: "Varna", venueName: "Padel Club", durationMinutes: 90);
        TestData.AddParticipant(match, Player, ParticipantStatus.Joined);
        dbContext.SaveChanges();

        var response = await participationService.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Player.Id }, new PageRequestData());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(match.Id, item.Id);
        Assert.AreEqual("Padel night", item.Title);
        Assert.AreEqual("Padel", item.SportName);
        Assert.AreEqual(SportIcon.TableTennisPaddle, item.SportIcon);
        Assert.AreEqual("Padel Club", item.VenueName);
        Assert.AreEqual("Varna", item.City);
        Assert.AreEqual(TestData.Today.AddDays(4), item.Date);
        Assert.AreEqual(new TimeOnly(19, 30), item.StartsAt);
        Assert.AreEqual(90, item.DurationMinutes);
        Assert.AreEqual(ParticipantStatus.Joined, item.Status);
        Assert.AreEqual(MatchStatus.Open, item.MatchStatus);
        Assert.AreEqual(0, item.WaitlistPosition);
        Assert.IsFalse(item.IsOrganiser);
        Assert.IsFalse(item.CanRate);
    }

    /// <summary>Verifies GetSinglePageAsync MarksTheMatchesTheUserOrganises behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_MarksTheMatchesTheUserOrganises()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddMatch(dbContext, FutureDate, organiser: Player);
        TestData.AddParticipant(match, Player, ParticipantStatus.Joined);
        dbContext.SaveChanges();

        var response = await participationService.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Player.Id }, new PageRequestData());

        Assert.IsTrue(response.ResponseData.PageItems.Single().IsOrganiser);
    }

    /// <summary>Verifies GetSinglePageAsync CanRateOnlyAfterTheMatchIsCompleted ForPlayersWhoAttended behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_CanRateOnlyAfterTheMatchIsCompleted_ForPlayersWhoAttended()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var rateable = AddPlayerMatch(dbContext, Player, ParticipantStatus.Attended, TestData.Today.AddDays(-2), matchStatus: MatchStatus.Completed);
        var noShow = AddPlayerMatch(dbContext, Player, ParticipantStatus.NoShow, TestData.Today.AddDays(-3), matchStatus: MatchStatus.Completed);
        var notCompleted = AddPlayerMatch(dbContext, Player, ParticipantStatus.Attended, TestData.Today.AddDays(-4));

        var response = await participationService.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Player.Id, Tab = MyMatchesTab.Past }, new PageRequestData());

        var canRate = response.ResponseData.PageItems.ToDictionary(x => x.Id, x => x.CanRate);
        Assert.IsTrue(canRate[rateable.Id]);
        Assert.IsFalse(canRate[noShow.Id]);
        Assert.IsFalse(canRate[notCompleted.Id]);
    }

    /// <summary>Verifies WaitlistTab ShowsThePositionInTheWaitingList behavior.</summary>
    [TestMethod]
    public async Task WaitlistTab_ShowsThePositionInTheWaitingList()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var match = AddMatch(dbContext, FutureDate, maxPlayers: 1);
        AddParticipants(dbContext, match, ParticipantStatus.Joined, 1);
        var first = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted, joinedOn: scope.ServiceProvider.GetRequiredService<TestTimeProvider>().LocalNow.AddDays(-3));
        TestData.AddParticipant(match, Player, ParticipantStatus.Waitlisted, joinedOn: scope.ServiceProvider.GetRequiredService<TestTimeProvider>().LocalNow.AddDays(-2));
        var last = TestData.AddParticipant(match, TestData.NewUser(), ParticipantStatus.Waitlisted, joinedOn: scope.ServiceProvider.GetRequiredService<TestTimeProvider>().LocalNow.AddDays(-1));
        dbContext.SaveChanges();

        async Task<int> PositionOf(ApplicationUser user)
        {
            var response = await participationService.GetSinglePageAsync(
                new MyMatchesRequestData { UserId = user.Id, Tab = MyMatchesTab.Waitlist }, new PageRequestData());
            return response.ResponseData.PageItems.Single().WaitlistPosition;
        }

        Assert.AreEqual(1, await PositionOf(first.User));
        Assert.AreEqual(2, await PositionOf(Player));
        Assert.AreEqual(3, await PositionOf(last.User));
    }

    /// <summary>Verifies GetSinglePageAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetSinglePageAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, participationService) = await CreateServicesAsync(scope.ServiceProvider);
        var matches = Enumerable.Range(1, 5)
            .Select(i => AddPlayerMatch(dbContext, Player, ParticipantStatus.Joined, TestData.Today.AddDays(i)))
            .ToList();

        var response = await participationService.GetSinglePageAsync(
            new MyMatchesRequestData { UserId = Player.Id },
            new PageRequestData { PageNumber = 2, PageSize = 2 });

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(
            new[] { matches[2].Id, matches[3].Id },
            response.ResponseData.PageItems.Select(x => x.Id).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }
}
