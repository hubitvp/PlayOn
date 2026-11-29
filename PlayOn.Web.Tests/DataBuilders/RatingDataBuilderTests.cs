using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels.Ratings;

namespace PlayOn.Web.Tests.DataBuilders;

/// <summary>
/// Unit tests for <see cref="RatingDataBuilder"/> verifying rating form conversion and filtering of unrated players.
/// </summary>
[TestClass]
public class RatingDataBuilderTests
{
    /// <summary>
    /// Builder instance under test.
    /// </summary>
    private readonly RatingDataBuilder builder = new();

    /// <summary>
    /// Verifies that <see cref="RatingDataBuilder.RatingFormToRequestData(Guid, RatingFormViewModel)"/> maps match and rater IDs and includes only players with a non-null score.
    /// </summary>
    [TestMethod]
    public void RatingFormToRequestData_IncludesOnlyPlayersWithAScore()
    {
        var raterId = Guid.NewGuid();
        var matchId = Guid.NewGuid();
        var rated1 = Guid.NewGuid();
        var skipped = Guid.NewGuid();
        var rated2 = Guid.NewGuid();

        var form = new RatingFormViewModel
        {
            MatchId = matchId,
            Players = new List<RatingPlayerInputModel>
            {
                new() { UserId = rated1, Score = 5, Comment = "Great teammate" },
                new() { UserId = skipped, Score = null, Comment = "ignored" },
                new() { UserId = rated2, Score = 3, Comment = null },
            }
        };

        var result = builder.RatingFormToRequestData(raterId, form);
        var entries = result.Entries.ToList();

        Assert.AreEqual(matchId, result.MatchId);
        Assert.AreEqual(raterId, result.RaterId);
        Assert.AreEqual(2, entries.Count);

        Assert.AreEqual(rated1, entries[0].RatedUserId);
        Assert.AreEqual(5, (int)entries[0].Score);
        Assert.AreEqual("Great teammate", entries[0].Comment);

        Assert.AreEqual(rated2, entries[1].RatedUserId);
        Assert.AreEqual(3, (int)entries[1].Score);
        Assert.IsNull(entries[1].Comment);
    }

    /// <summary>
    /// Verifies that a rating form where all players have a <see langword="null"/> score produces no rating entries.
    /// </summary>
    [TestMethod]
    public void RatingFormToRequestData_NoScores_YieldsNoEntries()
    {
        var form = new RatingFormViewModel
        {
            MatchId = Guid.NewGuid(),
            Players = new List<RatingPlayerInputModel>
            {
                new() { UserId = Guid.NewGuid(), Score = null },
            }
        };

        var result = builder.RatingFormToRequestData(Guid.NewGuid(), form);

        Assert.AreEqual(0, result.Entries.Count());
    }

    /// <summary>
    /// Verifies that an empty player list produces no rating entries.
    /// </summary>
    [TestMethod]
    public void RatingFormToRequestData_NoPlayers_YieldsNoEntries()
    {
        var form = new RatingFormViewModel { MatchId = Guid.NewGuid(), Players = new List<RatingPlayerInputModel>() };

        var result = builder.RatingFormToRequestData(Guid.NewGuid(), form);

        Assert.AreEqual(0, result.Entries.Count());
    }
}