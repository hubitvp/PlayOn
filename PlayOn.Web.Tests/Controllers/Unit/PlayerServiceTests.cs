using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.EntityConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Players.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class PlayerServiceTests
{
    private sealed class Fixture
    {
        public Fixture(
            IEnumerable<ApplicationUser>? users = null,
            IEnumerable<Sport>? sports = null,
            IEnumerable<SportPreference>? preferences = null,
            IEnumerable<MatchParticipant>? participants = null,
            IEnumerable<PlayerRating>? ratings = null)
        {
            Users = new RepositoryMock<ApplicationUser>(users);
            Sports = new RepositoryMock<Sport>(sports);
            Preferences = new RepositoryMock<SportPreference>(preferences);
            Participants = new RepositoryMock<MatchParticipant>(participants);
            Ratings = new RepositoryMock<PlayerRating>(ratings);

            Sut = new PlayerService(
                Users.Object, Sports.Object, Preferences.Object, Participants.Object, Ratings.Object);
        }

        public RepositoryMock<ApplicationUser> Users { get; }

        public RepositoryMock<Sport> Sports { get; }

        public RepositoryMock<SportPreference> Preferences { get; }

        public RepositoryMock<MatchParticipant> Participants { get; }

        public RepositoryMock<PlayerRating> Ratings { get; }

        public PlayerService Sut { get; }
    }

    private static MatchParticipant Participation(Guid userId, ParticipantStatus status, bool lateCancel = false)
        => new() { MatchId = Guid.NewGuid(), UserId = userId, Status = status, IsLateCancel = lateCancel };

    private static PlayerUpdateRequestData UpdateRequest(Guid userId, params PlayerSkillRequestData[] skills) => new()
    {
        UserId = userId,
        DisplayName = "Jordan",
        City = "Plovdiv",
        Skills = skills.ToList()
    };

    // ---------- GetProfileAsync ----------

    [TestMethod]
    public async Task GetProfileAsync_UnknownPlayer_ReturnsNotFound()
    {
        var f = new Fixture(users: new[] { TestData.NewUser() });

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetProfileAsync_InactivePlayer_ReturnsNotFound()
    {
        var inactive = TestData.NewUser("Gone", isActive: false);
        var f = new Fixture(users: new[] { inactive });

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), inactive.Id);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetProfileAsync_MapsPlayerCountsAndRatings()
    {
        var player = TestData.NewUser("Mila", "Varna");
        player.ReliabilityScore = 88;
        player.MatchesPlayed = 12;
        var rater = TestData.NewUser("Rater");
        var scenario = new MatchScenario(new DateOnly(2026, 11, 1), title: "Some match");

        var participations = new[]
        {
            Participation(player.Id, ParticipantStatus.Attended),
            Participation(player.Id, ParticipantStatus.Attended),
            Participation(player.Id, ParticipantStatus.Attended),
            Participation(player.Id, ParticipantStatus.NoShow),
            Participation(player.Id, ParticipantStatus.Cancelled, lateCancel: true),
            Participation(player.Id, ParticipantStatus.Cancelled, lateCancel: false),
            Participation(Guid.NewGuid(), ParticipantStatus.Attended)
        };

        var ratings = new[]
        {
            TestData.NewRating(scenario.Match, rater, player, 5),
            TestData.NewRating(scenario.Match, rater, player, 4),
            TestData.NewRating(scenario.Match, rater, player, 1, isHidden: true),
            TestData.NewRating(scenario.Match, rater, rater, 2)
        };

        var f = new Fixture(new[] { player }, participants: participations, ratings: ratings);

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), player.Id);

        ResponseAssert.Succeeded(response);
        var profile = response.ResponseData;
        Assert.AreEqual(player.Id, profile.Id);
        Assert.AreEqual("Mila", profile.DisplayName);
        Assert.AreEqual("Varna", profile.City);
        Assert.AreEqual(88, profile.ReliabilityScore);
        Assert.AreEqual(12, profile.MatchesPlayed);
        Assert.AreEqual(3, profile.AttendedCount);
        Assert.AreEqual(1, profile.NoShowCount);
        Assert.AreEqual(1, profile.LateCancelCount);
        Assert.AreEqual(2, profile.RatingCount, "Hidden ratings are not counted.");
        Assert.AreEqual(4.5, profile.AverageRating);
    }

    [TestMethod]
    public async Task GetProfileAsync_PlayerWithoutRatings_HasNoAverage()
    {
        var player = TestData.NewUser();
        var f = new Fixture(new[] { player });

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), player.Id);

        Assert.AreEqual(0, response.ResponseData.RatingCount);
        Assert.IsNull(response.ResponseData.AverageRating);
        Assert.AreEqual(0, response.ResponseData.Skills.Count);
        Assert.AreEqual(0, response.ResponseData.RecentRatings.Count);
    }

    [TestMethod]
    public async Task GetProfileAsync_ListsSkillsOrderedBySportName()
    {
        var player = TestData.NewUser();
        var tennis = TestData.NewSport("Tennis");
        var basketball = TestData.NewSport("Basketball");
        var preferences = new[]
        {
            TestData.NewPreference(player, tennis, TestData.HighestSkill),
            TestData.NewPreference(player, basketball, TestData.LowestSkill),
            TestData.NewPreference(TestData.NewUser("Other"), tennis, TestData.LowestSkill)
        };
        var f = new Fixture(new[] { player }, preferences: preferences);

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), player.Id);

        var skills = response.ResponseData.Skills;
        CollectionAssert.AreEqual(new[] { "Basketball", "Tennis" }, skills.Select(x => x.SportName).ToList());
        Assert.AreEqual(TestData.LowestSkill, skills[0].SkillLevel);
        Assert.AreEqual(TestData.HighestSkill, skills[1].SkillLevel);
    }

    [TestMethod]
    public async Task GetProfileAsync_RecentRatingsContainOnlyVisibleRatingsWithComments()
    {
        var player = TestData.NewUser();
        var rater = TestData.NewUser("Rater One");
        var match = new MatchScenario(new DateOnly(2026, 11, 1), title: "Cup final").Match;
        var ratings = new[]
        {
            TestData.NewRating(match, rater, player, 5, "Great player"),
            TestData.NewRating(match, rater, player, 3, null),
            TestData.NewRating(match, rater, player, 3, string.Empty),
            TestData.NewRating(match, rater, player, 1, "Hidden comment", isHidden: true)
        };
        var f = new Fixture(new[] { player }, ratings: ratings);

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), player.Id);

        var recent = response.ResponseData.RecentRatings.Single();
        Assert.AreEqual("Rater One", recent.RaterName);
        Assert.AreEqual(5, recent.Score);
        Assert.AreEqual("Great player", recent.Comment);
        Assert.AreEqual("Cup final", recent.MatchTitle);
    }

    [TestMethod]
    public async Task GetProfileAsync_RecentRatingsAreLimited()
    {
        var player = TestData.NewUser();
        var match = new MatchScenario(new DateOnly(2026, 11, 1)).Match;
        var ratings = Enumerable.Range(0, ParticipationRules.RecentRatingsCount + 3)
            .Select(i => TestData.NewRating(match, TestData.NewUser($"Rater {i}"), player, 4, $"Comment {i}"))
            .ToList();
        var f = new Fixture(new[] { player }, ratings: ratings);

        var response = await f.Sut.GetProfileAsync(Guid.NewGuid(), player.Id);

        Assert.AreEqual(ParticipationRules.RecentRatingsCount, response.ResponseData.RecentRatings.Count);
        Assert.AreEqual(ratings.Count, response.ResponseData.RatingCount);
    }

    [TestMethod]
    public async Task GetProfileAsync_IsOwnProfile_DependsOnTheViewer()
    {
        var player = TestData.NewUser();
        var f = new Fixture(new[] { player });

        var own = await f.Sut.GetProfileAsync(player.Id, player.Id);
        var other = await f.Sut.GetProfileAsync(Guid.NewGuid(), player.Id);
        var anonymous = await f.Sut.GetProfileAsync(Guid.Empty, player.Id);

        Assert.IsTrue(own.ResponseData.IsOwnProfile);
        Assert.IsFalse(other.ResponseData.IsOwnProfile);
        Assert.IsFalse(anonymous.ResponseData.IsOwnProfile);
    }

    // ---------- GetForEditAsync ----------

    [TestMethod]
    public async Task GetForEditAsync_UnknownUser_ReturnsNotFound()
    {
        var f = new Fixture(users: new[] { TestData.NewUser() });

        var response = await f.Sut.GetForEditAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetForEditAsync_InactiveUserCanStillBeEdited()
    {
        var user = TestData.NewUser("Quiet", isActive: false);
        var f = new Fixture(users: new[] { user });

        var response = await f.Sut.GetForEditAsync(user.Id);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual("Quiet", response.ResponseData.DisplayName);
    }

    [TestMethod]
    public async Task GetForEditAsync_ListsEverySportWithTheUsersSkillOrNull()
    {
        var user = TestData.NewUser("Sam", "Ruse");
        var tennis = TestData.NewSport("Tennis");
        var football = TestData.NewSport("Football");
        var preference = TestData.NewPreference(user, football, TestData.HighestSkill);
        var f = new Fixture(new[] { user }, new[] { tennis, football }, new[] { preference });

        var response = await f.Sut.GetForEditAsync(user.Id);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(user.Id, response.ResponseData.UserId);
        Assert.AreEqual("Ruse", response.ResponseData.City);
        var skills = response.ResponseData.Skills;
        CollectionAssert.AreEqual(new[] { "Football", "Tennis" }, skills.Select(x => x.SportName).ToList());
        Assert.AreEqual(TestData.HighestSkill, skills[0].SkillLevel);
        Assert.IsNull(skills[1].SkillLevel);
        Assert.AreEqual(football.Id, skills[0].SportId);
    }

    // ---------- UpdateAsync ----------

    [TestMethod]
    public async Task UpdateAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.UpdateAsync(null!));
    }

    [TestMethod]
    public async Task UpdateAsync_MissingDisplayName_ReturnsInvalidInput()
    {
        var user = TestData.NewUser();
        var f = new Fixture(new[] { user });
        var request = UpdateRequest(user.Id);
        request.DisplayName = string.Empty;

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Users.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_CityLongerThanAllowed_ReturnsInvalidInput()
    {
        var user = TestData.NewUser();
        var f = new Fixture(new[] { user });
        var request = UpdateRequest(user.Id);
        request.City = new string('c', ApplicationUserConstants.CityMaxLength + 1);

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task UpdateAsync_UnknownUser_ReturnsNotFound()
    {
        var f = new Fixture(new[] { TestData.NewUser() });

        var response = await f.Sut.UpdateAsync(UpdateRequest(Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task UpdateAsync_UnknownSport_ReturnsFailureOnTheSkillMember()
    {
        var user = TestData.NewUser();
        var f = new Fixture(new[] { user }, new[] { TestData.NewSport() });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = Guid.NewGuid(), SkillLevel = TestData.LowestSkill }));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.InvalidSport, response);
        ResponseAssert.HasErrorOnMember(string.Format(FormMembers.SkillLevelFormat, 0), response);
        Assert.AreEqual(0, f.Users.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_SameSportTwice_FlagsTheSecondSelection()
    {
        var user = TestData.NewUser();
        var sport = TestData.NewSport();
        var f = new Fixture(new[] { user }, new[] { sport });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = TestData.LowestSkill },
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = TestData.HighestSkill }));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(PlayerMessages.DuplicateSport, response);
        ResponseAssert.HasErrorOnMember(string.Format(FormMembers.SkillLevelFormat, 1), response);
        Assert.AreEqual(0, f.Users.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_UndefinedSkillLevel_ReturnsFailure()
    {
        var user = TestData.NewUser();
        var sport = TestData.NewSport();
        var f = new Fixture(new[] { user }, new[] { sport });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = (SkillLevel)999 }));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(ValidationMessages.InvalidSkillLevel, response);
    }

    [TestMethod]
    public async Task UpdateAsync_ValidRequest_UpdatesTheProfileWithTrimmedTextAndSavesOnce()
    {
        var user = TestData.NewUser("Old name", "Old city");
        var f = new Fixture(new[] { user });
        var request = UpdateRequest(user.Id);
        request.DisplayName = "  Jordan  ";
        request.City = "  Plovdiv ";

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        Assert.AreEqual("Jordan", user.DisplayName);
        Assert.AreEqual("Plovdiv", user.City);
        Assert.AreEqual(1, f.Users.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_NewSkill_AddsAPreference()
    {
        var user = TestData.NewUser();
        var sport = TestData.NewSport();
        var f = new Fixture(new[] { user }, new[] { sport });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = TestData.HighestSkill }));

        ResponseAssert.Succeeded(response);
        var added = f.Preferences.Added.Single();
        Assert.AreEqual(user.Id, added.UserId);
        Assert.AreEqual(sport.Id, added.SportId);
        Assert.AreEqual(TestData.HighestSkill, added.SkillLevel);
    }

    [TestMethod]
    public async Task UpdateAsync_ExistingSkill_ChangesTheLevelInsteadOfAddingAnother()
    {
        var user = TestData.NewUser();
        var sport = TestData.NewSport();
        var existing = TestData.NewPreference(user, sport, TestData.LowestSkill);
        var f = new Fixture(new[] { user }, new[] { sport }, new[] { existing });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = TestData.HighestSkill }));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(TestData.HighestSkill, existing.SkillLevel);
        Assert.AreEqual(0, f.Preferences.Added.Count);
        Assert.AreEqual(0, f.Preferences.Removed.Count);
    }

    [TestMethod]
    public async Task UpdateAsync_ClearedSkill_RemovesTheExistingPreference()
    {
        var user = TestData.NewUser();
        var sport = TestData.NewSport();
        var existing = TestData.NewPreference(user, sport, TestData.LowestSkill);
        var f = new Fixture(new[] { user }, new[] { sport }, new[] { existing });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = null }));

        ResponseAssert.Succeeded(response);
        Assert.AreSame(existing, f.Preferences.Removed.Single());
        Assert.AreEqual(0, f.Preferences.Added.Count);
    }

    [TestMethod]
    public async Task UpdateAsync_ClearingASkillThatWasNeverSet_DoesNothing()
    {
        var user = TestData.NewUser();
        var sport = TestData.NewSport();
        var f = new Fixture(new[] { user }, new[] { sport });

        var response = await f.Sut.UpdateAsync(UpdateRequest(
            user.Id,
            new PlayerSkillRequestData { SportId = sport.Id, SkillLevel = null }));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, f.Preferences.Removed.Count);
        Assert.AreEqual(0, f.Preferences.Added.Count);
    }
}
