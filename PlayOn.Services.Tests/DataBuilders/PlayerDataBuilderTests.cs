using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Data.Players;
using PlayOn.Services.Data.Players.ResponseModels;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for PlayerDataBuilderTests.</summary>
[TestClass]
public class PlayerDataBuilderTests
{
    private static PlayerRow CreateRow(int? reliability = 92)
    {
        return new PlayerRow
        {
            Id = ModelFactory.Id(14),
            DisplayName = "Casey Wilson",
            City = "Sofia",
            IsActive = true,
            ReliabilityScore = reliability,
            MatchesPlayed = 9
        };
    }

    private static PlayerProfileResponseModel BuildProfile(
        PlayerRow row,
        int ratingCount,
        int ratingSum,
        bool isOwnProfile = false)
    {
        return PlayerDataBuilder.PlayerToProfileResponseModel(
            row,
            attended: 7,
            noShow: 1,
            lateCancel: 2,
            ratingCount: ratingCount,
            ratingSum: ratingSum,
            skills: new List<PlayerSkillResponseModel>(),
            recentRatings: new List<PlayerRatingResponseModel>(),
            isOwnProfile: isOwnProfile);
    }

    /// <summary>Verifies Player Row Projection Maps Every Field.</summary>
    [TestMethod]
    public void PlayerRowProjection_MapsEveryField()
    {
        var user = ModelFactory.CreateUser(14, "Casey Wilson", "Sofia", isActive: false, matchesPlayed: 9, reliability: 92);

        var result = PlayerDataBuilder.PlayerRowProjection().Compile()(user);

        Assert.AreEqual(user.Id, result.Id);
        Assert.AreEqual("Casey Wilson", result.DisplayName);
        Assert.AreEqual("Sofia", result.City);
        Assert.IsFalse(result.IsActive);
        Assert.AreEqual(92, result.ReliabilityScore);
        Assert.AreEqual(9, result.MatchesPlayed);
    }

    /// <summary>Verifies Player Skill Projection Maps Sport And Skill Level.</summary>
    [TestMethod]
    public void PlayerSkillProjection_MapsSportAndSkillLevel()
    {
        var preference = new SportPreference
        {
            UserId = ModelFactory.Id(1),
            SportId = ModelFactory.Id(2),
            Sport = ModelFactory.CreateSport(2, "Tennis", SportIcon.TableTennisPaddle),
            SkillLevel = SkillLevel.Advanced
        };

        var result = PlayerDataBuilder.PlayerSkillProjection().Compile()(preference);

        Assert.AreEqual("Tennis", result.SportName);
        Assert.AreEqual(SportIcon.TableTennisPaddle, result.SportIcon);
        Assert.AreEqual(SkillLevel.Advanced, result.SkillLevel);
    }

    /// <summary>Verifies Player Rating Projection Maps Rater Score Comment And Match Title.</summary>
    [TestMethod]
    public void PlayerRatingProjection_MapsRaterScoreCommentAndMatchTitle()
    {
        var match = ModelFactory.CreateMatch();
        var rating = new PlayerRating
        {
            MatchId = match.Id,
            Match = match,
            RaterId = ModelFactory.Id(2),
            Rater = ModelFactory.CreateUser(2, "Jordan Lee"),
            RatedUserId = ModelFactory.Id(3),
            Score = 5,
            Comment = "Superb teammate."
        };

        var result = PlayerDataBuilder.PlayerRatingProjection().Compile()(rating);

        Assert.AreEqual("Jordan Lee", result.RaterName);
        Assert.AreEqual(5, result.Score);
        Assert.AreEqual("Superb teammate.", result.Comment);
        Assert.AreEqual("Saturday Morning Football", result.MatchTitle);
    }

    /// <summary>Verifies Player Rating Projection Rating Without Comment Has Null Comment.</summary>
    [TestMethod]
    public void PlayerRatingProjection_RatingWithoutComment_HasNullComment()
    {
        var match = ModelFactory.CreateMatch();
        var rating = new PlayerRating
        {
            MatchId = match.Id,
            Match = match,
            Rater = ModelFactory.CreateUser(2),
            Score = 3,
            Comment = null
        };

        var result = PlayerDataBuilder.PlayerRatingProjection().Compile()(rating);

        Assert.IsNull(result.Comment);
    }

    /// <summary>Verifies Player To Profile Response Model Maps Player And Counters.</summary>
    [TestMethod]
    public void PlayerToProfileResponseModel_MapsPlayerAndCounters()
    {
        var row = CreateRow();

        var result = BuildProfile(row, ratingCount: 4, ratingSum: 18, isOwnProfile: true);

        Assert.AreEqual(row.Id, result.Id);
        Assert.AreEqual("Casey Wilson", result.DisplayName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(92, result.ReliabilityScore);
        Assert.AreEqual(9, result.MatchesPlayed);
        Assert.AreEqual(7, result.AttendedCount);
        Assert.AreEqual(1, result.NoShowCount);
        Assert.AreEqual(2, result.LateCancelCount);
        Assert.AreEqual(4, result.RatingCount);
        Assert.IsTrue(result.IsOwnProfile);
    }

    /// <summary>Verifies Player To Profile Response Model Keeps The Same Skill And Rating Lists.</summary>
    [TestMethod]
    public void PlayerToProfileResponseModel_KeepsTheSameSkillAndRatingLists()
    {
        var skills = new List<PlayerSkillResponseModel>();
        var ratings = new List<PlayerRatingResponseModel>();

        var result = PlayerDataBuilder.PlayerToProfileResponseModel(CreateRow(), 0, 0, 0, 0, 0, skills, ratings, false);

        Assert.AreSame(skills, result.Skills);
        Assert.AreSame(ratings, result.RecentRatings);
    }

    /// <summary>Verifies Player To Profile Response Model No Ratings Average Rating Is Null.</summary>
    [TestMethod]
    public void PlayerToProfileResponseModel_NoRatings_AverageRatingIsNull()
    {
        var result = BuildProfile(CreateRow(), ratingCount: 0, ratingSum: 0);

        Assert.IsNull(result.AverageRating);
    }

    /// <summary>Verifies Player To Profile Response Model Average Rating Is The Sum Divided By The Count.</summary>
    [TestMethod]
    [DataRow(1, 5, 5.0)]
    [DataRow(2, 9, 4.5)]
    [DataRow(4, 18, 4.5)]
    [DataRow(3, 6, 2.0)]
    public void PlayerToProfileResponseModel_AverageRating_IsTheSumDividedByTheCount(int count, int sum, double expected)
    {
        var result = BuildProfile(CreateRow(), count, sum);

        Assert.IsNotNull(result.AverageRating);
        Assert.AreEqual(expected, result.AverageRating.Value, 0.0001);
    }

    /// <summary>Verifies Player To Profile Response Model Average Rating Is Not Rounded To An Integer.</summary>
    [TestMethod]
    public void PlayerToProfileResponseModel_AverageRating_IsNotRoundedToAnInteger()
    {
        var result = BuildProfile(CreateRow(), ratingCount: 3, ratingSum: 10);

        Assert.IsNotNull(result.AverageRating);
        Assert.AreEqual(10.0 / 3.0, result.AverageRating.Value, 0.0001);
    }

    /// <summary>Verifies Player To Profile Response Model No Reliability Score Stays Null.</summary>
    [TestMethod]
    public void PlayerToProfileResponseModel_NoReliabilityScore_StaysNull()
    {
        var result = BuildProfile(CreateRow(reliability: null), 0, 0);

        Assert.IsNull(result.ReliabilityScore);
    }

    /// <summary>Verifies Player To Edit Response Model Uses The Player Id As The User Id And Keeps The Skills.</summary>
    [TestMethod]
    public void PlayerToEditResponseModel_UsesThePlayerIdAsTheUserIdAndKeepsTheSkills()
    {
        var row = CreateRow();
        var skills = new List<PlayerSkillOptionResponseModel>();

        var result = PlayerDataBuilder.PlayerToEditResponseModel(row, skills);

        Assert.AreEqual(row.Id, result.UserId);
        Assert.AreEqual("Casey Wilson", result.DisplayName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreSame(skills, result.Skills);
    }

    /// <summary>Verifies Skill To Entity Maps The Ids And The Skill Level.</summary>
    [TestMethod]
    [DataRow(SkillLevel.Beginner)]
    [DataRow(SkillLevel.Intermediate)]
    [DataRow(SkillLevel.Advanced)]
    public void SkillToEntity_MapsTheIdsAndTheSkillLevel(SkillLevel level)
    {
        var result = PlayerDataBuilder.SkillToEntity(ModelFactory.Id(1), ModelFactory.Id(2), level);

        Assert.AreEqual(ModelFactory.Id(1), result.UserId);
        Assert.AreEqual(ModelFactory.Id(2), result.SportId);
        Assert.AreEqual(level, result.SkillLevel);
    }
}
