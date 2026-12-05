using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using System.Globalization;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Services.Data.Players.ResponseModels;
using PlayOn.Web.ViewModels.Players;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class PlayerDataBuilderTests
{
    private readonly PlayerDataBuilder builder = new();

    // ---- Profile

    [TestMethod]
    public void PlayerProfileToViewModel_MapsTheStatistics()
    {
        var result = builder.PlayerProfileToViewModel(Samples.PlayerProfile());

        Assert.AreEqual(Samples.Id(14), result.Id);
        Assert.AreEqual("Casey Wilson", result.DisplayName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(92, result.Reliability);
        Assert.AreEqual(9, result.MatchesPlayed);
        Assert.AreEqual(7, result.AttendedCount);
        Assert.AreEqual(1, result.NoShowCount);
        Assert.AreEqual(2, result.LateCancelCount);
        Assert.AreEqual(4, result.RatingCount);
        Assert.IsTrue(result.IsOwnProfile);
    }

    [TestMethod]
    public void PlayerProfileToViewModel_NoReliabilityScoreYet_StaysNull()
    {
        var result = builder.PlayerProfileToViewModel(Samples.PlayerProfile(reliability: null));

        Assert.IsNull(result.Reliability);
    }

    [TestMethod]
    [DataRow(4.5, "4.5")]
    [DataRow(5.0, "5.0")]
    [DataRow(3.0, "3.0")]
    [DataRow(4.04, "4.0")]
    public void PlayerProfileToViewModel_AverageRating_HasOneDecimalAndADotSeparator(double average, string expected)
    {
        var result = builder.PlayerProfileToViewModel(Samples.PlayerProfile(averageRating: average));

        Assert.AreEqual(expected, result.AverageRating);
    }

    [TestMethod]
    public void PlayerProfileToViewModel_AverageRating_IsNotAffectedByTheCurrentCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("bg-BG");

            var result = builder.PlayerProfileToViewModel(Samples.PlayerProfile(averageRating: 4.5));

            Assert.AreEqual("4.5", result.AverageRating);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void PlayerProfileToViewModel_NoRatingsYet_AverageRatingStaysNull()
    {
        var result = builder.PlayerProfileToViewModel(Samples.PlayerProfile(averageRating: null));

        Assert.IsNull(result.AverageRating);
    }

    [TestMethod]
    public void PlayerProfileToViewModel_MapsSkillsAndRecentRatingsInOrder()
    {
        var source = Samples.PlayerProfile(
            skills: [Samples.PlayerSkill(SkillLevel.Beginner), Samples.PlayerSkill(SkillLevel.Advanced)],
            ratings: [Samples.PlayerRating("First"), Samples.PlayerRating("Second")]);

        var result = builder.PlayerProfileToViewModel(source);

        CollectionAssert.AreEqual(
            new[] { SkillLevel.Beginner, SkillLevel.Advanced },
            result.Skills.Select(x => x.SkillLevel).ToArray());
        CollectionAssert.AreEqual(
            new[] { "First", "Second" },
            result.RecentRatings.Select(x => x.Comment).ToArray());
    }

    [TestMethod]
    public void PlayerProfileToViewModel_NoSkillsOrRatings_GivesEmptyLists()
    {
        var result = builder.PlayerProfileToViewModel(Samples.PlayerProfile());

        Assert.AreEqual(0, result.Skills.Count);
        Assert.AreEqual(0, result.RecentRatings.Count);
    }

    [TestMethod]
    public void PlayerSkillToViewModel_MapsTheSportAndTheLevel()
    {
        var result = builder.PlayerSkillToViewModel(Samples.PlayerSkill(SkillLevel.Intermediate));

        Assert.AreEqual("Tennis", result.SportName);
        Assert.AreEqual(SportIcon.TableTennisPaddle.ToCssClass(), result.SportIcon);
        Assert.AreEqual(SkillLevel.Intermediate, result.SkillLevel);
    }

    [TestMethod]
    public void PlayerRatingToViewModel_MapsEveryField()
    {
        var result = builder.PlayerRatingToViewModel(Samples.PlayerRating());

        Assert.AreEqual("Jordan Lee", result.RaterName);
        Assert.AreEqual(5, result.Score);
        Assert.AreEqual("Superb teammate.", result.Comment);
        Assert.AreEqual("Saturday Morning Football", result.MatchTitle);
    }

    [TestMethod]
    public void PlayerRatingToViewModel_NoComment_StaysNull()
    {
        var result = builder.PlayerRatingToViewModel(Samples.PlayerRating(comment: null));

        Assert.IsNull(result.Comment);
    }

    // ---- Edit

    [TestMethod]
    public void PlayerSkillOptionToViewModel_MapsSportNameAndLevel()
    {
        var result = builder.PlayerSkillOptionToViewModel(Samples.SkillOption(2, "Padel", SkillLevel.Advanced));

        Assert.AreEqual(Samples.Id(2), result.SportId);
        Assert.AreEqual("Padel", result.SportName);
        Assert.AreEqual(SkillLevel.Advanced, result.SkillLevel);
    }

    [TestMethod]
    public void PlayerSkillOptionToViewModel_NoLevelChosenYet_StaysNull()
    {
        var result = builder.PlayerSkillOptionToViewModel(Samples.SkillOption(2, "Padel", null));

        Assert.IsNull(result.SkillLevel);
    }

    [TestMethod]
    public void PlayerEditToViewModel_MapsNameCityAndOneInputPerSport()
    {
        var source = Samples.PlayerEdit(Samples.SkillOption(1, "Football"), Samples.SkillOption(2, "Padel"));

        var result = builder.PlayerEditToViewModel(source);

        Assert.AreEqual("Casey Wilson", result.DisplayName);
        Assert.AreEqual("Sofia", result.City);
        CollectionAssert.AreEqual(
            new[] { "Football", "Padel" },
            result.Skills.Select(x => x.SportName).ToArray());
    }

    [TestMethod]
    public void PlayerEditApplyDisplayData_RefreshesTheSportNamesButKeepsTheChosenLevels()
    {
        var target = new ProfileEditViewModel
        {
            DisplayName = "Typed",
            City = "Typed city",
            Skills =
            [
                new PlayerSkillInputModel { SportId = Samples.Id(1), SportName = "old", SkillLevel = SkillLevel.Advanced },
                new PlayerSkillInputModel { SportId = Samples.Id(2), SportName = "old", SkillLevel = null }
            ]
        };
        var source = Samples.PlayerEdit(Samples.SkillOption(1, "Football"), Samples.SkillOption(2, "Padel"));

        var result = builder.PlayerEditApplyDisplayData(target, source);

        Assert.AreSame(target, result);
        Assert.AreEqual("Typed", result.DisplayName);
        CollectionAssert.AreEqual(new[] { "Football", "Padel" }, result.Skills.Select(x => x.SportName).ToArray());
        Assert.AreEqual(SkillLevel.Advanced, result.Skills[0].SkillLevel);
        Assert.IsNull(result.Skills[1].SkillLevel);
    }

    [TestMethod]
    public void PlayerEditApplyDisplayData_SportMissingFromTheSource_KeepsItsName()
    {
        var target = new ProfileEditViewModel
        {
            Skills = [new PlayerSkillInputModel { SportId = Samples.Id(99), SportName = "Removed sport" }]
        };

        var result = builder.PlayerEditApplyDisplayData(target, Samples.PlayerEdit(Samples.SkillOption(1)));

        Assert.AreEqual("Removed sport", result.Skills[0].SportName);
    }

    [TestMethod]
    public void PlayerEditToRequestData_MapsTheUserTheProfileAndEverySkill()
    {
        var form = new ProfileEditViewModel
        {
            DisplayName = "New Name",
            City = "Plovdiv",
            Skills =
            [
                new PlayerSkillInputModel { SportId = Samples.Id(1), SportName = "Football", SkillLevel = SkillLevel.Beginner },
                new PlayerSkillInputModel { SportId = Samples.Id(2), SportName = "Padel", SkillLevel = null }
            ]
        };

        var result = builder.PlayerEditToRequestData(Samples.Id(14), form);

        Assert.AreEqual(Samples.Id(14), result.UserId);
        Assert.AreEqual("New Name", result.DisplayName);
        Assert.AreEqual("Plovdiv", result.City);
        Assert.AreEqual(2, result.Skills.Count);
        Assert.AreEqual(Samples.Id(1), result.Skills[0].SportId);
        Assert.AreEqual(SkillLevel.Beginner, result.Skills[0].SkillLevel);
        Assert.AreEqual(Samples.Id(2), result.Skills[1].SportId);
        Assert.IsNull(result.Skills[1].SkillLevel);
    }
}
