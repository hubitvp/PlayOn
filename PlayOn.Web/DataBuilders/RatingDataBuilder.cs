using PlayOn.Services.Data.Ratings.RequestData;
using PlayOn.Services.Data.Ratings.ResponseModels;
using PlayOn.Web.ViewModels.Ratings;

namespace PlayOn.Web.DataBuilders;

/// <summary>Maps between the rating form view models and the rating service models.</summary>
public class RatingDataBuilder : DataBuilder
{
    /// <summary>
    /// Maps the data of the rating form to its view model, with one row for every player to rate.
    /// </summary>
    public RatingFormViewModel
        RatingFormToViewModel(RatingFormResponseModel source)
    {
        var result = new RatingFormViewModel
        {
            MatchId = source.MatchId,
            MatchTitle = source.MatchTitle,
            Players = source.Players
                .Select(RatingPlayerToViewModel)
                .ToList()
        };

        return result;
    }

    /// <summary>Maps a player that can be rated to an input row of the rating form.</summary>
    public RatingPlayerInputModel
        RatingPlayerToViewModel(RatingPlayerResponseModel source)
    {
        var result = new RatingPlayerInputModel
        {
            UserId = source.UserId,
            DisplayName = source.DisplayName,
            City = source.City
        };

        return result;
    }

    /// <summary>
    /// Refills the read-only fields of a posted rating form so it can be shown again with the typed values.
    /// </summary>
    public RatingFormViewModel
        RatingFormApplyDisplayData(
            RatingFormViewModel target,
            RatingFormResponseModel source)
    {
        target.MatchTitle = source.MatchTitle;

        foreach (var player in target.Players)
        {
            var match = source.Players.SingleOrDefault(x => x.UserId == player.UserId);

            if (match != null)
            {
                player.DisplayName = match.DisplayName;
                player.City = match.City;
            }
        }

        return target;
    }

    /// <summary>
    /// Maps the submitted rating form to the service request. Players without a score are left out.
    /// </summary>
    public RatingRequestData
        RatingFormToRequestData(
            Guid raterId,
            RatingFormViewModel source)
    {
        var result = new RatingRequestData
        {
            MatchId = source.MatchId,
            RaterId = raterId,
            Entries = source.Players
                .Where(x => x.Score.HasValue)
                .Select(x => new RatingEntryRequestData
                {
                    RatedUserId = x.UserId,
                    Score = x.Score!.Value,
                    Comment = x.Comment
                })
                .ToList()
        };

        return result;
    }
}
