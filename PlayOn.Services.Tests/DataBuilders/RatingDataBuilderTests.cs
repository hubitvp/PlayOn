using PlayOn.Common.Enums;
using PlayOn.Services.Data.Ratings.RequestData;
using PlayOn.Services.Data.Ratings.ResponseModels;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for RatingDataBuilderTests.</summary>
[TestClass]
public class RatingDataBuilderTests
{
    /// <summary>Verifies Rating Info Projection Maps Id Title Status And Deleted Flag.</summary>
    [TestMethod]
    public void RatingInfoProjection_MapsIdTitleStatusAndDeletedFlag()
    {
        var match = ModelFactory.CreateMatch(6, MatchStatus.Completed);
        match.IsDeleted = true;

        var result = RatingDataBuilder.RatingInfoProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual(MatchStatus.Completed, result.Status);
        Assert.IsTrue(result.IsDeleted);
    }

    /// <summary>Verifies Rating Player Projection Maps The User Fields.</summary>
    [TestMethod]
    public void RatingPlayerProjection_MapsTheUserFields()
    {
        var match = ModelFactory.CreateMatch();
        var participant = ModelFactory.AddParticipant(match, 5, ParticipantStatus.Attended, displayName: "Riley Adams", city: "Burgas");

        var result = RatingDataBuilder.RatingPlayerProjection().Compile()(participant);

        Assert.AreEqual(ModelFactory.Id(5), result.UserId);
        Assert.AreEqual("Riley Adams", result.DisplayName);
        Assert.AreEqual("Burgas", result.City);
    }

    /// <summary>Verifies Rating Form To Response Model Maps Match And Keeps The Players List.</summary>
    [TestMethod]
    public void RatingFormToResponseModel_MapsMatchAndKeepsThePlayersList()
    {
        var players = new List<RatingPlayerResponseModel>();

        var result = RatingDataBuilder.RatingFormToResponseModel(ModelFactory.Id(6), "Friday Night Basketball", players);

        Assert.AreEqual(ModelFactory.Id(6), result.MatchId);
        Assert.AreEqual("Friday Night Basketball", result.MatchTitle);
        Assert.AreSame(players, result.Players);
    }

    /// <summary>Verifies Rating To Entity Maps Ids Score And Comment And Is Not Hidden.</summary>
    [TestMethod]
    public void RatingToEntity_MapsIdsScoreAndComment_AndIsNotHidden()
    {
        var entry = new RatingEntryRequestData
        {
            RatedUserId = ModelFactory.Id(9),
            Score = 4,
            Comment = "Reliable and always on time."
        };

        var result = RatingDataBuilder.RatingToEntity(ModelFactory.Id(6), ModelFactory.Id(8), entry);

        Assert.AreEqual(ModelFactory.Id(6), result.MatchId);
        Assert.AreEqual(ModelFactory.Id(8), result.RaterId);
        Assert.AreEqual(ModelFactory.Id(9), result.RatedUserId);
        Assert.AreEqual(4, result.Score);
        Assert.AreEqual("Reliable and always on time.", result.Comment);
        Assert.IsFalse(result.IsHidden);
    }

    /// <summary>Verifies Rating To Entity Comment With Surrounding Spaces Is Trimmed.</summary>
    [TestMethod]
    public void RatingToEntity_CommentWithSurroundingSpaces_IsTrimmed()
    {
        var entry = new RatingEntryRequestData { RatedUserId = ModelFactory.Id(9), Score = 5, Comment = "   Great game!  " };

        var result = RatingDataBuilder.RatingToEntity(ModelFactory.Id(6), ModelFactory.Id(8), entry);

        Assert.AreEqual("Great game!", result.Comment);
    }

    /// <summary>Verifies Rating To Entity Empty Or Whitespace Comment Becomes Null.</summary>
    [TestMethod]
    [DataRow((string?)null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("\t\r\n")]
    public void RatingToEntity_EmptyOrWhitespaceComment_BecomesNull(string? comment)
    {
        var entry = new RatingEntryRequestData { RatedUserId = ModelFactory.Id(9), Score = 3, Comment = comment };

        var result = RatingDataBuilder.RatingToEntity(ModelFactory.Id(6), ModelFactory.Id(8), entry);

        Assert.IsNull(result.Comment);
    }
}
