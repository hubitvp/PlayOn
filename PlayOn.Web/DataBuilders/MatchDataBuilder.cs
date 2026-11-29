using Microsoft.AspNetCore.Mvc.Rendering;
using PlayOn.Common.Helpers;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Attendance.RequestData;
using PlayOn.Services.Data.Attendance.ResponseModels;
using PlayOn.Services.Data.Match.RequestData;
using PlayOn.Services.Data.Match.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Match;
using System.Globalization;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Maps between the match view models and the match, attendance and option service models.
/// </summary>
public class MatchDataBuilder : DataBuilder
{
    private readonly IDisplayFormatter displayFormatter;

    /// <summary>Initializes a new instance of the <see cref="MatchDataBuilder"/> class.</summary>
    public MatchDataBuilder(
        IDisplayFormatter displayFormatter)
    {
        this.displayFormatter = displayFormatter;
    }

    /// <summary>
    /// Maps the match search form to a service request. An unparsable start date is treated as no
    /// date.
    /// </summary>
    public MatchSearchRequestData
        MatchSearchToRequestData(
            MatchViewModel source)
    {
        var result = new MatchSearchRequestData
        {
            SearchTerm = source.SearchTerm,
            SportId = source.SportId,
            City = source.City,
            From = DateOnly.TryParse(
                source.From,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date)
                ? date
                : null,
            Skill = source.Skill,
            OnlyWithFreeSpots = source.OnlyWithFreeSpots,
            Sort = source.Sort,
        };

        return result;
    }

    /// <summary>Fills the match list view model from a service response.</summary>
    public MatchViewModel ToViewModel(
        MatchViewModel model,
        MatchResponseModel source)
    {
        return ToViewModel(model, source.Page, source.Options);
    }

    /// <summary>
    /// Fills the match list view model with a page of match cards and the sport, court and venue
    /// options.
    /// </summary>
    public MatchViewModel
        ToViewModel(
            MatchViewModel model,
            PageResult<MatchCardResponseModel> servicePage,
            MatchOptionsResponseModel optionsResponseModel)
    {

        var targetPage = PageResultToViewModel(servicePage, MatchCardToViewModel);


        IReadOnlyList<SelectListItem> sportOptions = optionsResponseModel.SportOptions
            .Select(x => SportOptionToSelectListItem(x, model.SportId))
            .ToList();

        IReadOnlyList<CourtOptionViewModel> courtOptions = optionsResponseModel.CourtOptions
            .Select(CourtOptionToViewModel)
            .ToList();

        IReadOnlyList<VenueOptionViewModel> venueOptions = optionsResponseModel.VenueOptions
            .Select(VenueOptionToViewModel)
            .ToList();


        model.SportOptions = sportOptions;
        model.CourtOptions = courtOptions;
        model.VenueOptions = venueOptions;
        model.Page = targetPage;

        return model;
    }

    /// <summary>Maps a match to its card view model, with formatted start time and price.</summary>
    public MatchCardViewModel
        MatchCardToViewModel(
            MatchCardResponseModel source)
    {
        var result = new MatchCardViewModel
        {
            Id = source.Id,
            Slug = Slug.Create(source.Title),
            Title = source.Title,
            SportName = source.SportName,
            SportIcon = source.SportIcon.ToCssClass(),
            VenueName = source.VenueName,
            City = source.City,
            StartsAt = displayFormatter.ShortDateTime(source.Date.ToDateTime(source.StartsAt)),
            DurationMinutes = source.DurationMinutes,
            Joined = source.Joined,
            MaxPlayers = source.MaxPlayers,
            Waitlisted = source.Waitlisted,
            MinSkill = source.MinSkill,
            PricePerPlayer = displayFormatter.Price(source.PricePerPlayer),
            Status = source.Status
        };

        return result;
    }

    /// <summary>
    /// Maps the details of a match to its view model, including the end time, the permissions of
    /// the current user and the participants.
    /// </summary>
    public MatchDetailsViewModel
        MatchDetailsToViewModel(
            MatchDetailsResponseModel source,
            string slug)
    {
        var start = source.Date.ToDateTime(source.StartsAt);

        var result = new MatchDetailsViewModel
        {
            Id = source.Id,
            Slug = slug,
            Title = source.Title,
            Description = source.Description,
            Status = source.Status,
            CancelReason = source.CancelReason,
            SportName = source.SportName,
            SportIcon = source.SportIcon.ToCssClass(),
            StartsAt = displayFormatter.DateTime(start),
            EndsAt = displayFormatter.Time(start.AddMinutes(source.DurationMinutes)),
            DurationMinutes = source.DurationMinutes,
            VenueName = source.VenueName,
            Address = source.Address,
            City = source.City,
            CourtName = source.CourtName,
            Surface = source.Surface,
            MinPlayers = source.MinPlayers,
            MaxPlayers = source.MaxPlayers,
            Joined = source.Joined,
            Waitlisted = source.Waitlisted,
            MinSkill = source.MinSkill,
            MaxSkill = source.MaxSkill,
            PricePerPlayer = displayFormatter.Price(source.PricePerPlayer),
            OrganiserName = source.OrganiserName,
            OrganiserReliability = source.OrganiserReliability,
            CanManage = source.CanManage,
            CurrentUserStatus = source.CurrentUserStatus,
            CanJoin = source.CanJoin,
            CanLeave = source.CanLeave,
            CanTakeAttendance = source.CanTakeAttendance,
            CanRate = source.CanRate,
            Participants = source.Participants
                .Select(MatchParticipantToViewModel)
                .ToList()
        };

        return result;
    }

    /// <summary>Maps a participant of a match to its view model.</summary>
    public MatchParticipantViewModel
        MatchParticipantToViewModel(
            MatchParticipantResponseModel source)
    {
        var result = new MatchParticipantViewModel
        {
            UserId = source.UserId,
            DisplayName = source.DisplayName,
            City = source.City,
            Status = source.Status,
            IsOrganiser = source.IsOrganiser,
            Reliability = source.Reliability
        };

        return result;
    }

    /// <summary>Maps the editable data of a match to the edit form.</summary>
    public MatchEditViewModel
        MatchEditToViewModel(
            MatchEditResponseModel source)
    {
        var result = new MatchEditViewModel
        {
            MatchId = source.Id,
            RowVersion = source.RowVersion,
            Title = source.Title,
            Description = source.Description,
            DurationMinutes = source.DurationMinutes,
            MinPlayers = source.MinPlayers,
            MaxPlayers = source.MaxPlayers,
            MinSkill = source.MinSkill,
            MaxSkill = source.MaxSkill,
            PricePerPlayer = source.PricePerPlayer,
        };

        return MatchEditApplyDisplayData(result, source.EditDisplayDataResponseModel);
    }


    /// <summary>
    /// Fills the read-only part of the edit form (sport, court, venue, start time, joined players)
    /// from the display data, so that a posted form can be shown again.
    /// </summary>
    public MatchEditViewModel
        MatchEditApplyDisplayData(
            MatchEditViewModel target,
            MatchEditDisplayDataResponseModel source)
    {
        target.EditDisplayData = new EditDisplayData
        {
            SportName = source.SportName,
            SportIcon = source.SportIcon.ToCssClass(),
            CourtName = source.CourtName,
            CourtCapacity = source.CourtCapacity,
            VenueName = source.VenueName,
            City = source.City,
            StartsAt = displayFormatter.DateTime(source.Date.ToDateTime(source.StartsAt)),
            JoinedCount = source.JoinedCount,
        };

        return target;
    }



    /// <summary>
    /// Fills the read-only part of the edit form from the full edit response of the service.
    /// </summary>
    public MatchEditViewModel
        MatchEditApplyDisplayData(
            MatchEditViewModel target,
            MatchEditResponseModel source)
    {
        return MatchEditApplyDisplayData(target, source.EditDisplayDataResponseModel);
    }

    /// <summary>Maps the submitted edit form to the update request of the service.</summary>
    public MatchUpdateRequestData
        MatchEditToRequestData(
            Guid matchId,
            Guid userId,
            bool userIsAdmin,
            MatchEditViewModel source)
    {
        var result = new MatchUpdateRequestData
        {
            MatchId = matchId,
            UserId = userId,
            UserIsAdmin = userIsAdmin,
            RowVersion = source.RowVersion,
            Title = source.Title,
            Description = source.Description,
            DurationMinutes = source.DurationMinutes,
            MinPlayers = source.MinPlayers,
            MaxPlayers = source.MaxPlayers,
            MinSkill = source.MinSkill,
            MaxSkill = source.MaxSkill,
            PricePerPlayer = source.PricePerPlayer
        };

        return result;
    }

    /// <summary>
    /// Maps a sport option to a dropdown item, selecting it when it is the currently chosen sport.
    /// </summary>
    public SelectListItem
        SportOptionToSelectListItem(
            SportOptionResponseModel source,
            Guid? selectedSportId)
    {
        var target = new SelectListItem
        {
            Text = source.Name,
            Value = source.Id.ToString(),
            Selected = source.Id == selectedSportId
        };
        return target;
    }

    /// <summary>
    /// Maps a court option to its view model, including the sports it can be used for.
    /// </summary>
    public CourtOptionViewModel
        CourtOptionToViewModel(
            CourtOptionResponseModel source)
    {
        var result = new CourtOptionViewModel
        {
            CourtId = source.CourtId,
            Name = source.Name,
            Surface = source.Surface.ToString(),
            Capacity = source.Capacity,
            SportIds = source.SportIds,
        };

        return result;
    }

    /// <summary>
    /// Maps a venue slot to a selectable option, with a label and its start and closing time in
    /// minutes since midnight.
    /// </summary>
    public VenueOptionViewModel
        VenueOptionToViewModel(
            VenueOptionResponseModel source)
    {
        var target = new VenueOptionViewModel
        {
            Id = source.Id,
            Label = $"{displayFormatter.ShortDate(source.Date)}, {displayFormatter.Time(source.StartsAt)} - {source.Name}, {source.City}",
            Date = displayFormatter.Date(source.Date),
            StartMinutes = source.StartsAt.Hour * 60 + source.StartsAt.Minute,
            CloseMinutes = source.ClosesAt.Hour * 60 + source.ClosesAt.Minute
        };

        return target;
    }

    /// <summary>Maps the data of a match to the cancel form.</summary>
    public MatchCancelViewModel
        MatchCancelToViewModel(
            Guid matchId,
            MatchCancelResponseModel source)
    {
        var result = new MatchCancelViewModel { MatchId = matchId };

        return MatchCancelApplyDisplayData(result, source);
    }

    /// <summary>
    /// Fills the read-only part of the cancel form from the service data, so that a posted form can
    /// be shown again.
    /// </summary>
    public MatchCancelViewModel
        MatchCancelApplyDisplayData(
            MatchCancelViewModel target,
            MatchCancelResponseModel source)
    {
        target.Title = source.Title;
        target.VenueName = source.VenueName;
        target.StartsAt = displayFormatter.DateTime(source.Date.ToDateTime(source.StartsAt));
        target.JoinedCount = source.JoinedCount;

        return target;
    }

    /// <summary>Maps the submitted cancel form to the cancel request of the service.</summary>
    public MatchCancelRequestData
        MatchCancelToRequestData(
            Guid matchId,
            Guid userId,
            bool userIsAdmin,
            MatchCancelViewModel source)
    {
        var result = new MatchCancelRequestData
        {
            MatchId = matchId,
            UserId = userId,
            UserIsAdmin = userIsAdmin,
            Reason = source.Reason
        };

        return result;
    }

    /// <summary>Maps the attendance data of a match to the attendance form.</summary>
    public MatchAttendanceViewModel
        AttendanceToViewModel(AttendanceResponseModel source)
    {
        var result = new MatchAttendanceViewModel
        {
            MatchId = source.MatchId,
            Players = source.Players
                .Select(AttendancePlayerToViewModel)
                .ToList()
        };

        return AttendanceApplyDisplayData(result, source);
    }

    /// <summary>
    /// Maps a player to a row of the attendance form, marked as attended by default.
    /// </summary>
    public MatchAttendanceInputModel
        AttendancePlayerToViewModel(AttendancePlayerResponseModel source)
    {
        var result = new MatchAttendanceInputModel
        {
            UserId = source.UserId,
            DisplayName = source.DisplayName,
            City = source.City,
            Attended = true
        };

        return result;
    }

    /// <summary>
    /// Fills the read-only part of the attendance form (match and player details) from the service
    /// data, so that a posted form can be shown again.
    /// </summary>
    public MatchAttendanceViewModel
        AttendanceApplyDisplayData(
            MatchAttendanceViewModel target,
            AttendanceResponseModel source)
    {
        target.Title = source.Title;
        target.VenueName = source.VenueName;
        target.StartsAt = displayFormatter.DateTime(source.Date.ToDateTime(source.StartsAt));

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

    /// <summary>Maps the submitted attendance form to the request of the service.</summary>
    public AttendanceRequestData
        AttendanceToRequestData(
            Guid matchId,
            Guid actorId,
            bool actorIsAdmin,
            MatchAttendanceViewModel source)
    {
        var result = new AttendanceRequestData
        {
            MatchId = matchId,
            ActorId = actorId,
            ActorIsAdmin = actorIsAdmin,
            Entries = source.Players
                .Select(x => new AttendanceEntryRequestData
                {
                    UserId = x.UserId,
                    Attended = x.Attended
                })
                .ToList()
        };

        return result;
    }



    /// <summary>
    /// Adds the sport, court and venue options to a create form so that a posted form can be shown
    /// again.
    /// </summary>
    public MatchCreateInputModel
        EmbedOptionsToViewModel(
            MatchCreateInputModel target,
            MatchOptionsResponseModel options)
    {
        target.SportOptions = options.SportOptions
            .Select(x => SportOptionToSelectListItem(x, target.SportId))
            .ToList();

        target.CourtOptions = options.CourtOptions
            .Select(CourtOptionToViewModel)
            .ToList();

        target.VenueOptions = options.VenueOptions
            .Select(VenueOptionToViewModel)
            .ToList();

        return target;
    }


    /// <summary>
    /// Creates an empty create form that contains the sport, court and venue options.
    /// </summary>
    public MatchCreateInputModel
        ToViewModel(
            MatchOptionsResponseModel options)
    {
        MatchCreateInputModel model = new MatchCreateInputModel();

        model.SportOptions = options.SportOptions
            .Select(x => SportOptionToSelectListItem(x, null))
            .ToList();

        model.CourtOptions = options.CourtOptions
            .Select(CourtOptionToViewModel)
            .ToList();

        model.VenueOptions = options.VenueOptions
            .Select(VenueOptionToViewModel)
            .ToList();

        return model;
    }



    /// <summary>Maps the submitted create form to the create request of the service.</summary>
    public MatchCreateRequestData
        MatchCreateInputToRequestData(
            Guid organiserId,
            MatchCreateInputModel source)
    {
        var result = new MatchCreateRequestData
        {
            OrganiserId = organiserId,
            SportId = source.SportId,
            CourtId = source.CourtId,
            VenueId = source.VenueId,
            Title = source.Title,
            Description = source.Description,
            DurationMinutes = source.DurationMinutes,
            MinPlayers = source.MinPlayers,
            MaxPlayers = source.MaxPlayers,
            MinSkill = source.MinSkill,
            MaxSkill = source.MaxSkill,
            PricePerPlayer = source.PricePerPlayer
        };

        return result;
    }
}