using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Services.Data.Ratings.ResponseModels;
using PlayOn.Web.ViewModels.Ratings;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class RatingDataBuilderTests
{
    private readonly RatingDataBuilder builder = new();

    [TestMethod]
    public void RatingPlayerToViewModel_MapsThePlayerAndLeavesTheScoreAndCommentEmpty()
    {
        var result = builder.RatingPlayerToViewModel(Samples.RatingPlayer(3, "Sam", "Varna"));

        Assert.AreEqual(Samples.Id(3), result.UserId);
        Assert.AreEqual("Sam", result.DisplayName);
        Assert.AreEqual("Varna", result.City);
        Assert.IsNull(result.Score);
        Assert.IsNull(result.Comment);
    }

    [TestMethod]
    public void RatingFormToViewModel_MapsMatchAndPlayersInOrder()
    {
        var source = Samples.RatingForm(Samples.RatingPlayer(1), Samples.RatingPlayer(2), Samples.RatingPlayer(3));

        var result = builder.RatingFormToViewModel(source);

        Assert.AreEqual(Samples.Id(6), result.MatchId);
        Assert.AreEqual("Friday Night Basketball", result.MatchTitle);
        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2), Samples.Id(3) },
            result.Players.Select(x => x.UserId).ToArray());
    }

    [TestMethod]
    public void RatingFormToViewModel_NoPlayers_GivesAnEmptyList()
    {
        var result = builder.RatingFormToViewModel(Samples.RatingForm());

        Assert.AreEqual(0, result.Players.Count);
    }

    [TestMethod]
    public void RatingFormApplyDisplayData_KeepsTheSubmittedScoreAndComment()
    {
        var target = new RatingFormViewModel
        {
            MatchId = Samples.Id(6),
            MatchTitle = "old",
            Players =
            [
                new RatingPlayerInputModel { UserId = Samples.Id(1), DisplayName = "x", City = "x", Score = 5, Comment = "Great" }
            ]
        };
        var source = Samples.RatingForm(Samples.RatingPlayer(1, "Ann", "Ruse"));

        var result = builder.RatingFormApplyDisplayData(target, source);

        Assert.AreSame(target, result);
        Assert.AreEqual("Friday Night Basketball", result.MatchTitle);
        Assert.AreEqual("Ann", result.Players[0].DisplayName);
        Assert.AreEqual("Ruse", result.Players[0].City);
        Assert.AreEqual(5, result.Players[0].Score);
        Assert.AreEqual("Great", result.Players[0].Comment);
    }

    [TestMethod]
    public void RatingFormApplyDisplayData_PlayerMissingFromTheSource_IsLeftUnchanged()
    {
        var target = new RatingFormViewModel
        {
            Players = [new RatingPlayerInputModel { UserId = Samples.Id(99), DisplayName = "Ghost", City = "Nowhere" }]
        };

        var result = builder.RatingFormApplyDisplayData(target, Samples.RatingForm(Samples.RatingPlayer(1)));

        Assert.AreEqual("Ghost", result.Players[0].DisplayName);
        Assert.AreEqual("Nowhere", result.Players[0].City);
    }

    [TestMethod]
    public void RatingFormToRequestData_MapsMatchAndRater()
    {
        var form = new RatingFormViewModel { MatchId = Samples.Id(6), MatchTitle = "t" };

        var result = builder.RatingFormToRequestData(Samples.Id(9), form);

        Assert.AreEqual(Samples.Id(6), result.MatchId);
        Assert.AreEqual(Samples.Id(9), result.RaterId);
        Assert.AreEqual(0, result.Entries.Count);
    }

    [TestMethod]
    public void RatingFormToRequestData_OnlyPlayersWithAScoreBecomeEntries()
    {
        var form = new RatingFormViewModel
        {
            MatchId = Samples.Id(6),
            Players =
            [
                new RatingPlayerInputModel { UserId = Samples.Id(1), DisplayName = "a", City = "a", Score = 5, Comment = "Great" },
                new RatingPlayerInputModel { UserId = Samples.Id(2), DisplayName = "b", City = "b", Score = null, Comment = "Ignored" },
                new RatingPlayerInputModel { UserId = Samples.Id(3), DisplayName = "c", City = "c", Score = 2, Comment = null }
            ]
        };

        var result = builder.RatingFormToRequestData(Samples.Id(9), form);

        Assert.AreEqual(2, result.Entries.Count);
        Assert.AreEqual(Samples.Id(1), result.Entries[0].RatedUserId);
        Assert.AreEqual(5, result.Entries[0].Score);
        Assert.AreEqual("Great", result.Entries[0].Comment);
        Assert.AreEqual(Samples.Id(3), result.Entries[1].RatedUserId);
        Assert.AreEqual(2, result.Entries[1].Score);
        Assert.IsNull(result.Entries[1].Comment);
    }

    [TestMethod]
    public void RatingFormToRequestData_AScoreOfZeroIsStillAScore()
    {
        var form = new RatingFormViewModel
        {
            Players = [new RatingPlayerInputModel { UserId = Samples.Id(1), DisplayName = "a", City = "a", Score = 0 }]
        };

        var result = builder.RatingFormToRequestData(Samples.Id(9), form);

        Assert.AreEqual(1, result.Entries.Count);
        Assert.AreEqual(0, result.Entries[0].Score);
    }
}
