using PlayOn.Common.Enums;
using PlayOn.Common.Helpers;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Participation.RequestData;
using PlayOn.Services.Data.Participation.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Participation;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Maps between the participation view models and the participation service models.
/// </summary>
public class ParticipationDataBuilder : DataBuilder
{
    private readonly IDisplayFormatter displayFormatter;

    /// <summary>
    /// Initializes a new instance of the <see cref="ParticipationDataBuilder"/> class.
    /// </summary>
    public ParticipationDataBuilder(IDisplayFormatter displayFormatter)
    {
        this.displayFormatter = displayFormatter;
    }


    /// <summary>Creates the request for joining or leaving a match.</summary>
    public ParticipationRequestData
        ParticipationToRequestData(
            Guid matchId,
            Guid userId)
    {
        var result = new ParticipationRequestData
        {
            MatchId = matchId,
            UserId = userId
        };

        return result;
    }

    /// <summary>Creates the request for the matches of a user on the given tab.</summary>
    public MyMatchesRequestData
        MyMatchesToRequestData(
            Guid userId,
            MyMatchesTab tab)
    {
        var result = new MyMatchesRequestData
        {
            UserId = userId,
            Tab = tab,
        };

        return result;
    }


    /// <summary>Maps a page of the user's matches to the view model of the given tab.</summary>
    public MyMatchesViewModel
        MyMatchesToViewModel(
            MyMatchesTab tab,
            PageResult<MyMatchResponseModel> servicePage)
    {
        var targetPage = PageResultToViewModel(servicePage, x =>
        {
            return MyMatchToViewModel(tab, x);
        });

        var result = new MyMatchesViewModel
        {
            Tab = tab,
            Page = targetPage,
        };

        return result;
    }

    /// <summary>
    /// Maps one of the user's matches to its view model. Leaving is only offered on the Upcoming
    /// and Waitlist tabs and never to the organiser.
    /// </summary>
    public MyMatchViewModel
        MyMatchToViewModel(
            MyMatchesTab tab,
            MyMatchResponseModel source)
    {
        var canLeave = (tab == MyMatchesTab.Upcoming || tab == MyMatchesTab.Waitlist)
            && !source.IsOrganiser;

        var result = new MyMatchViewModel
        {
            Id = source.Id,
            Slug = Slug.Create(source.Title),
            Title = source.Title,
            SportName = source.SportName,
            SportIcon = source.SportIcon.ToCssClass(),
            VenueName = source.VenueName,
            City = source.City,
            StartsAt = displayFormatter.ShortDateTime(source.Date.ToDateTime(source.StartsAt)),
            Status = source.Status,
            MatchStatus = source.MatchStatus,
            WaitlistPosition = source.WaitlistPosition,
            CanLeave = canLeave,
            CanRate = source.CanRate
        };

        return result;
    }

    /// <summary>
    /// Builds the message shown after joining: waiting list position, match confirmed, or plain
    /// joined.
    /// </summary>
    public string JoinToMessage(JoinMatchResponseModel source)
    {
        if (source.Status == ParticipantStatus.Waitlisted)
        {
            return $"The match is full. You are number {source.WaitlistPosition} on the waiting list.";
        }

        return source.MatchConfirmed
            ? "You joined the match. It now has enough players and is confirmed."
            : "You joined the match.";
    }

    /// <summary>
    /// Builds the message shown after leaving, which warns when a late cancellation counts as a
    /// strike.
    /// </summary>
    public string LeaveToMessage(LeaveMatchResponseModel source)
    {
        return source.IsLateCancel
            ? "You left the match. Leaving this late counts as a strike."
            : "You left the match.";
    }
}
