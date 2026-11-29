using PlayOn.Services.Data.Players.RequestData;
using PlayOn.Services.Data.Players.ResponseModels;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Players;
using System.Globalization;

namespace PlayOn.Web.DataBuilders;

/// <summary>Maps between the player profile view models and the player service models.</summary>
public class PlayerDataBuilder : DataBuilder
{
    /// <summary>
    /// Maps a player profile to its view model, including skills and recent ratings.
    /// </summary>
    public PlayerProfileViewModel
        PlayerProfileToViewModel(
            PlayerProfileResponseModel source)
    {
        var result = new PlayerProfileViewModel
        {
            Id = source.Id,
            DisplayName = source.DisplayName,
            City = source.City,
            Reliability = source.ReliabilityScore,
            MatchesPlayed = source.MatchesPlayed,
            AttendedCount = source.AttendedCount,
            NoShowCount = source.NoShowCount,
            LateCancelCount = source.LateCancelCount,
            RatingCount = source.RatingCount,
            AverageRating = source.AverageRating?.ToString("0.0", CultureInfo.InvariantCulture),
            IsOwnProfile = source.IsOwnProfile,
            Skills = source.Skills
                .Select(PlayerSkillToViewModel)
                .ToList(),
            RecentRatings = source.RecentRatings
                .Select(PlayerRatingToViewModel)
                .ToList()
        };

        return result;
    }

    /// <summary>
    /// Maps a skill of a player to its view model, with the CSS class of the sport icon.
    /// </summary>
    public PlayerSkillViewModel
        PlayerSkillToViewModel(PlayerSkillResponseModel source)
    {
        var result = new PlayerSkillViewModel
        {
            SportName = source.SportName,
            SportIcon = source.SportIcon.ToCssClass(),
            SkillLevel = source.SkillLevel
        };

        return result;
    }

    /// <summary>Maps a rating received by a player to its view model.</summary>
    public PlayerRatingViewModel
        PlayerRatingToViewModel(PlayerRatingResponseModel source)
    {
        var result = new PlayerRatingViewModel
        {
            RaterName = source.RaterName,
            Score = source.Score,
            Comment = source.Comment,
            MatchTitle = source.MatchTitle
        };

        return result;
    }

    /// <summary>Maps the editable profile data to the profile edit form.</summary>
    public ProfileEditViewModel
        PlayerEditToViewModel(PlayerEditResponseModel source)
    {
        var result = new ProfileEditViewModel
        {
            DisplayName = source.DisplayName,
            City = source.City,
            Skills = source.Skills
                .Select(PlayerSkillOptionToViewModel)
                .ToList()
        };

        return result;
    }

    /// <summary>Maps a skill option to an input row of the profile edit form.</summary>
    public PlayerSkillInputModel
        PlayerSkillOptionToViewModel(PlayerSkillOptionResponseModel source)
    {
        var result = new PlayerSkillInputModel
        {
            SportId = source.SportId,
            SportName = source.SportName,
            SkillLevel = source.SkillLevel
        };

        return result;
    }

    /// <summary>
    /// Refills the sport names of a posted profile form so it can be shown again with the typed values.
    /// </summary>
    public ProfileEditViewModel
        PlayerEditApplyDisplayData(
            ProfileEditViewModel target,
            PlayerEditResponseModel source)
    {
        foreach (var skill in target.Skills)
        {
            var match = source.Skills.SingleOrDefault(x => x.SportId == skill.SportId);

            if (match != null)
            {
                skill.SportName = match.SportName;
            }
        }

        return target;
    }

    /// <summary>Maps the submitted profile form to the update request of the service.</summary>
    public PlayerUpdateRequestData
        PlayerEditToRequestData(
            Guid userId,
            ProfileEditViewModel source)
    {
        var result = new PlayerUpdateRequestData
        {
            UserId = userId,
            DisplayName = source.DisplayName,
            City = source.City,
            Skills = source.Skills
                .Select(x => new PlayerSkillRequestData
                {
                    SportId = x.SportId,
                    SkillLevel = x.SkillLevel
                })
                .ToList()
        };

        return result;
    }
}
