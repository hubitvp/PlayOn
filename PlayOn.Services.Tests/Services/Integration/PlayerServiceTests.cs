using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.EntityConstants;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Players.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for PlayerServiceTests.</summary>
[TestClass]
public sealed class PlayerServiceTests : PlayOnServiceTest
{
    private readonly ApplicationUser player = TestData.NewUser("Maria", "Plovdiv", matchesPlayed: 12, reliabilityScore: 87);

    private static async Task<(PlayOnDbContext DbContext, IPlayerService PlayerService)> CreateServicesAsync(IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        return (dbContext, serviceProvider.GetRequiredService<IPlayerService>());
    }

    private static void Persist(PlayOnDbContext dbContext, params object[] entities)
    {
        dbContext.AddRange(entities);
        dbContext.SaveChanges();
    }

    private static ApplicationUser AddPlayer(PlayOnDbContext dbContext, ApplicationUser user)
    {
        dbContext.Users.Add(user);
        dbContext.SaveChanges();
        return user;
    }

    private static Match AddMatch(PlayOnDbContext dbContext, ApplicationUser user, ParticipantStatus status, bool lateCancel = false)
    {
        var sport = TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(TestData.Today.AddDays(-5));
        var match = TestData.NewMatch(TestData.NewUser("Organiser"), sport, court, venue, status: MatchStatus.Completed);
        TestData.AddParticipant(match, user, status, isLateCancel: lateCancel);
        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
        return match;
    }

    private static void AddParticipation(PlayOnDbContext dbContext, ApplicationUser user, ParticipantStatus status, bool lateCancel = false)
        => AddMatch(dbContext, user, status, lateCancel);

    private static void AddRating(PlayOnDbContext dbContext, ApplicationUser rated, int score, string? comment = null, bool hidden = false, string? rater = null, string? matchTitle = null)
    {
        var sport = TestData.NewSport();
        var court = TestData.NewCourt(sports: sport);
        var venue = TestData.NewVenue(TestData.Today.AddDays(-5));
        var match = TestData.NewMatch(TestData.NewUser("Organiser"), sport, court, venue, title: matchTitle, status: MatchStatus.Completed);
        TestData.NewRating(match, TestData.NewUser(rater), rated, score, comment, hidden);
        dbContext.Matches.Add(match);
        dbContext.SaveChanges();
    }

    // ---------------- GetProfileAsync ----------------

    /// <summary>Verifies GetProfileAsync UnknownOrInactivePlayer ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_UnknownOrInactivePlayer_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        var inactive = AddPlayer(dbContext, TestData.NewUser(isActive: false));

        ResponseAssert.HasStatus(await playerService.GetProfileAsync(Guid.Empty, Guid.NewGuid()), ServiceStatus.NotFound);
        ResponseAssert.HasStatus(await playerService.GetProfileAsync(Guid.Empty, inactive.Id), ServiceStatus.NotFound);
    }

    /// <summary>Verifies GetProfileAsync MapsThePlayer behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_MapsThePlayer()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);

        var response = await playerService.GetProfileAsync(Guid.Empty, player.Id);

        ResponseAssert.IsSuccess(response);
        var profile = response.ResponseData;
        Assert.AreEqual(player.Id, profile.Id);
        Assert.AreEqual("Maria", profile.DisplayName);
        Assert.AreEqual("Plovdiv", profile.City);
        Assert.AreEqual(87, profile.ReliabilityScore);
        Assert.AreEqual(12, profile.MatchesPlayed);
    }

    /// <summary>Verifies GetProfileAsync IsOwnProfileOnlyForTheSignedInOwner behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_IsOwnProfileOnlyForTheSignedInOwner()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var other = TestData.NewUser();
        Persist(dbContext, other);

        var own = await playerService.GetProfileAsync(player.Id, player.Id);
        var otherUser = await playerService.GetProfileAsync(other.Id, player.Id);
        var anonymous = await playerService.GetProfileAsync(Guid.Empty, player.Id);

        Assert.IsTrue(own.ResponseData.IsOwnProfile);
        Assert.IsFalse(otherUser.ResponseData.IsOwnProfile);
        Assert.IsFalse(anonymous.ResponseData.IsOwnProfile);
    }

    /// <summary>Verifies GetProfileAsync CountsAttendanceNoShowsAndLateCancellations behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_CountsAttendanceNoShowsAndLateCancellations()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        AddParticipation(dbContext, player, ParticipantStatus.Attended);
        AddParticipation(dbContext, player, ParticipantStatus.Attended);
        AddParticipation(dbContext, player, ParticipantStatus.NoShow);
        AddParticipation(dbContext, player, ParticipantStatus.Cancelled, lateCancel: true);
        AddParticipation(dbContext, player, ParticipantStatus.Cancelled, lateCancel: true);
        AddParticipation(dbContext, player, ParticipantStatus.Cancelled, lateCancel: true);
        AddParticipation(dbContext, player, ParticipantStatus.Cancelled, lateCancel: false); // an early cancellation is not a strike
        AddParticipation(dbContext, player, ParticipantStatus.Joined);
        AddParticipation(dbContext, TestData.NewUser(), ParticipantStatus.Attended);          // somebody else

        var profile = (await playerService.GetProfileAsync(Guid.Empty, player.Id)).ResponseData;

        Assert.AreEqual(2, profile.AttendedCount);
        Assert.AreEqual(1, profile.NoShowCount);
        Assert.AreEqual(3, profile.LateCancelCount);
    }

    /// <summary>Verifies GetProfileAsync WithoutRatings HasNoAverage behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_WithoutRatings_HasNoAverage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);

        var profile = (await playerService.GetProfileAsync(Guid.Empty, player.Id)).ResponseData;

        Assert.AreEqual(0, profile.RatingCount);
        Assert.IsNull(profile.AverageRating);
        Assert.AreEqual(0, profile.RecentRatings.Count);
    }

    /// <summary>Verifies GetProfileAsync AveragesTheVisibleRatingsOnly behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_AveragesTheVisibleRatingsOnly()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        AddRating(dbContext, player, 5);
        AddRating(dbContext, player, 4);
        AddRating(dbContext, player, 4);
        AddRating(dbContext, player, 1, hidden: true);
        AddRating(dbContext, TestData.NewUser(), 1); // somebody else

        var profile = (await playerService.GetProfileAsync(Guid.Empty, player.Id)).ResponseData;

        Assert.AreEqual(3, profile.RatingCount);
        Assert.AreEqual(13d / 3d, profile.AverageRating!.Value, 1e-9);
    }

    /// <summary>Verifies GetProfileAsync ListsTheSkillsOrderedBySportName behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_ListsTheSkillsOrderedBySportName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var tennis = TestData.NewSport("Tennis", SportIcon.TableTennisPaddle);
        var basketball = TestData.NewSport("Basketball", SportIcon.Basketball);
        Persist(dbContext, TestData.NewPreference(player, tennis, SkillLevel.Advanced));
        Persist(dbContext, TestData.NewPreference(player, basketball, SkillLevel.Beginner));
        Persist(dbContext, TestData.NewPreference(TestData.NewUser(), TestData.NewSport("Chess"), SkillLevel.Advanced));

        var profile = (await playerService.GetProfileAsync(Guid.Empty, player.Id)).ResponseData;

        CollectionAssert.AreEqual(new[] { "Basketball", "Tennis" }, profile.Skills.Select(x => x.SportName).ToList());
        Assert.AreEqual(SportIcon.Basketball, profile.Skills[0].SportIcon);
        Assert.AreEqual(SkillLevel.Beginner, profile.Skills[0].SkillLevel);
        Assert.AreEqual(SkillLevel.Advanced, profile.Skills[1].SkillLevel);
    }

    /// <summary>Verifies GetProfileAsync RecentRatingsAreTheVisibleOnesWithAComment behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_RecentRatingsAreTheVisibleOnesWithAComment()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        AddRating(dbContext, player, 5, "Great teammate", rater: "Ivan", matchTitle: "Derby");
        AddRating(dbContext, player, 3);                              // no comment
        AddRating(dbContext, player, 3, "");                          // empty comment
        AddRating(dbContext, player, 1, "Hidden comment", hidden: true);

        var profile = (await playerService.GetProfileAsync(Guid.Empty, player.Id)).ResponseData;

        var rating = profile.RecentRatings.Single();
        Assert.AreEqual("Ivan", rating.RaterName);
        Assert.AreEqual(5, rating.Score);
        Assert.AreEqual("Great teammate", rating.Comment);
        Assert.AreEqual("Derby", rating.MatchTitle);
        Assert.AreEqual(3, profile.RatingCount, "Visible ratings count even without a comment; the hidden one does not.");
    }

    /// <summary>Verifies GetProfileAsync ShowsAtMostTheConfiguredNumberOfRecentRatings behavior.</summary>
    [TestMethod]
    public async Task GetProfileAsync_ShowsAtMostTheConfiguredNumberOfRecentRatings()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        for (var i = 0; i < ParticipationRules.RecentRatingsCount + 3; i++)
        {
            AddRating(dbContext, player, 4, $"Comment {i}");
        }

        var profile = (await playerService.GetProfileAsync(Guid.Empty, player.Id)).ResponseData;

        Assert.AreEqual(ParticipationRules.RecentRatingsCount, profile.RecentRatings.Count);
        Assert.AreEqual(ParticipationRules.RecentRatingsCount + 3, profile.RatingCount);
    }

    // ---------------- GetForEditAsync ----------------

    /// <summary>Verifies GetForEditAsync UnknownPlayer ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_UnknownPlayer_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        ResponseAssert.HasStatus(await playerService.GetForEditAsync(Guid.NewGuid()), ServiceStatus.NotFound);
    }

    /// <summary>Verifies GetForEditAsync InactivePlayers CanStillBeEdited behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_InactivePlayers_CanStillBeEdited()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        var inactive = AddPlayer(dbContext, TestData.NewUser("Gone", isActive: false));

        ResponseAssert.IsSuccess(await playerService.GetForEditAsync(inactive.Id));
    }

    /// <summary>Verifies GetForEditAsync OffersEverySportWithTheSkillOfThePlayer behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_OffersEverySportWithTheSkillOfThePlayer()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var tennis = TestData.NewSport("Tennis");
        var basketball = TestData.NewSport("Basketball");
        var chess = TestData.NewSport("Chess");
        Persist(dbContext, tennis, basketball, chess);
        Persist(dbContext, TestData.NewPreference(player, tennis, SkillLevel.Intermediate));
        Persist(dbContext, TestData.NewPreference(TestData.NewUser(), basketball, SkillLevel.Advanced));

        var response = await playerService.GetForEditAsync(player.Id);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(player.Id, response.ResponseData.UserId);
        Assert.AreEqual("Maria", response.ResponseData.DisplayName);
        Assert.AreEqual("Plovdiv", response.ResponseData.City);
        var skills = response.ResponseData.Skills;
        CollectionAssert.AreEqual(new[] { "Basketball", "Chess", "Tennis" }, skills.Select(x => x.SportName).ToList());
        Assert.IsNull(skills[0].SkillLevel, "Another player's skill is not shown.");
        Assert.IsNull(skills[1].SkillLevel);
        Assert.AreEqual(SkillLevel.Intermediate, skills[2].SkillLevel);
        Assert.AreEqual(tennis.Id, skills[2].SportId);
    }

    // ---------------- UpdateAsync: validation ----------------

    private PlayerUpdateRequestData Update(params PlayerSkillRequestData[] skills) => new()
    {
        UserId = player.Id,
        DisplayName = "Maria Petrova",
        City = "Sofia",
        Skills = [.. skills]
    };

    /// <summary>Verifies UpdateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => playerService.UpdateAsync(null!));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    /// <summary>Verifies UpdateAsync DisplayNameTooShort IsInvalid behavior.</summary>
    [DataRow("A")]
    public async Task UpdateAsync_DisplayNameTooShort_IsInvalid(string name)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var request = Update();
        request.DisplayName = name;

        ResponseAssert.IsInvalidInput(await playerService.UpdateAsync(request));
    }

    /// <summary>Verifies UpdateAsync DisplayNameOrCityTooLong IsInvalid behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_DisplayNameOrCityTooLong_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var longName = Update();
        longName.DisplayName = new string('x', ApplicationUserConstants.DisplayNameMaxLength + 1);
        var longCity = Update();
        longCity.City = new string('x', ApplicationUserConstants.CityMaxLength + 1);

        ResponseAssert.IsInvalidInput(await playerService.UpdateAsync(longName));
        ResponseAssert.IsInvalidInput(await playerService.UpdateAsync(longCity));
        Assert.AreEqual("Maria", await dbContext.Users.AsNoTracking().Where(x => x.Id == player.Id).Select(x => x.DisplayName).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync CityTooShort IsInvalid behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_CityTooShort_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var request = Update();
        request.City = "S";

        ResponseAssert.IsInvalidInput(await playerService.UpdateAsync(request));
    }

    // ---------------- UpdateAsync: skills validation ----------------

    /// <summary>Verifies UpdateAsync UnknownPlayer ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UnknownPlayer_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        var request = Update();
        request.UserId = Guid.NewGuid();

        ResponseAssert.HasStatus(await playerService.UpdateAsync(request), ServiceStatus.NotFound);
    }

    /// <summary>Verifies UpdateAsync UnknownSport IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UnknownSport_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var sport = TestData.NewSport();
        Persist(dbContext, sport);

        var response = await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = SkillLevel.Beginner },
            new PlayerSkillRequestData { SportId = Guid.NewGuid(), SkillLevel = SkillLevel.Beginner }));

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSport, string.Format(FormMembers.SkillLevelFormat, 1));
        Assert.AreEqual("Maria", await dbContext.Users.AsNoTracking().Where(x => x.Id == player.Id).Select(x => x.DisplayName).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync SameSportTwice IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_SameSportTwice_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var sport = TestData.NewSport();
        Persist(dbContext, sport);

        var response = await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = SkillLevel.Beginner },
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = SkillLevel.Advanced }));

        ResponseAssert.IsInvalid(response, PlayerMessages.DuplicateSport, string.Format(FormMembers.SkillLevelFormat, 1));
    }

    /// <summary>Verifies UpdateAsync UndefinedSkillLevel IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UndefinedSkillLevel_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var sport = TestData.NewSport();
        Persist(dbContext, sport);

        var response = await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = (SkillLevel)99 }));

        ResponseAssert.IsInvalid(response, ValidationMessages.InvalidSkillLevel, string.Format(FormMembers.SkillLevelFormat, 0));
    }

    // ---------------- UpdateAsync: outcome ----------------

    /// <summary>Verifies UpdateAsync UpdatesTheProfileTrimmed behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UpdatesTheProfileTrimmed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var request = Update();
        request.DisplayName = "  Maria Petrova  ";
        request.City = "  Sofia ";

        var response = await playerService.UpdateAsync(request);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(player.Id, response.ResponseData);
        Assert.AreEqual("Maria Petrova", await dbContext.Users.AsNoTracking().Where(x => x.Id == player.Id).Select(x => x.DisplayName).SingleAsync());
        Assert.AreEqual("Sofia", await dbContext.Users.AsNoTracking().Where(x => x.Id == player.Id).Select(x => x.City).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync AddsNewSkills behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_AddsNewSkills()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var tennis = TestData.NewSport("Tennis");
        Persist(dbContext, tennis);

        ResponseAssert.IsSuccess(await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = tennis.Id, SkillLevel = SkillLevel.Intermediate })));

        var preference = dbContext.SportPreferences.AsNoTracking().Single();
        Assert.AreEqual(player.Id, preference.UserId);
        Assert.AreEqual(tennis.Id, preference.SportId);
        Assert.AreEqual(SkillLevel.Intermediate, preference.SkillLevel);
    }

    /// <summary>Verifies UpdateAsync ChangesAnExistingSkill WithoutAddingARow behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ChangesAnExistingSkill_WithoutAddingARow()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var tennis = TestData.NewSport("Tennis");
        Persist(dbContext, tennis);
        var existing = TestData.NewPreference(player, tennis, SkillLevel.Beginner);
        Persist(dbContext, existing);

        ResponseAssert.IsSuccess(await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = tennis.Id, SkillLevel = SkillLevel.Advanced })));

        Assert.AreEqual(1, dbContext.SportPreferences.AsNoTracking().Count());
        Assert.AreEqual(SkillLevel.Advanced, await dbContext.SportPreferences.AsNoTracking().Where(x => x.UserId == player.Id && x.SportId == tennis.Id).Select(x => x.SkillLevel).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync ClearingASkill RemovesIt AndClearingNothingIsHarmless behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ClearingASkill_RemovesIt_AndClearingNothingIsHarmless()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var tennis = TestData.NewSport("Tennis");
        var chess = TestData.NewSport("Chess");
        Persist(dbContext, tennis, chess);
        var existing = TestData.NewPreference(player, tennis, SkillLevel.Beginner);
        Persist(dbContext, existing);

        ResponseAssert.IsSuccess(await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = tennis.Id, SkillLevel = null },
            new PlayerSkillRequestData { SportId = chess.Id, SkillLevel = null })));

        Assert.AreEqual(0, dbContext.SportPreferences.AsNoTracking().Count());
    }

    /// <summary>Verifies UpdateAsync LeavesSkillsThatAreNotInTheRequestAndSkillsOfOthersAlone behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_LeavesSkillsThatAreNotInTheRequestAndSkillsOfOthersAlone()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, playerService) = await CreateServicesAsync(scope.ServiceProvider);
        AddPlayer(dbContext, player);
        var tennis = TestData.NewSport("Tennis");
        var chess = TestData.NewSport("Chess");
        Persist(dbContext, tennis, chess);
        var notMentioned = TestData.NewPreference(player, chess, SkillLevel.Advanced);
        var someoneElses = TestData.NewPreference(TestData.NewUser(), tennis, SkillLevel.Beginner);
        Persist(dbContext, notMentioned, someoneElses);

        ResponseAssert.IsSuccess(await playerService.UpdateAsync(Update(
            new PlayerSkillRequestData { SportId = tennis.Id, SkillLevel = SkillLevel.Intermediate })));

        Assert.AreEqual(3, dbContext.SportPreferences.AsNoTracking().Count());
        Assert.AreEqual(SkillLevel.Advanced, await dbContext.SportPreferences.AsNoTracking().Where(x => x.UserId == player.Id && x.SportId == chess.Id).Select(x => x.SkillLevel).SingleAsync());
        Assert.AreEqual(SkillLevel.Beginner, await dbContext.SportPreferences.AsNoTracking().Where(x => x.UserId == someoneElses.UserId && x.SportId == tennis.Id).Select(x => x.SkillLevel).SingleAsync());
    }
}
