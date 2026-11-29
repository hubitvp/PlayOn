using PlayOn.Services.Data.AdminDashboard.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Maps between the administration dashboard view models and the dashboard service models.
/// </summary>
public class AdminDashboardDataBuilder : DataBuilder
{
    private readonly IDisplayFormatter displayFormatter;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminDashboardDataBuilder"/> class.
    /// </summary>
    public AdminDashboardDataBuilder(IDisplayFormatter displayFormatter)
    {
        this.displayFormatter = displayFormatter;
    }

    /// <summary>
    /// Maps the dashboard statistics and the upcoming matches to the dashboard view model.
    /// </summary>
    public AdminDashboardViewModel
        DashboardToViewModel(AdminDashboardResponseModel source)
    {
        var result = new AdminDashboardViewModel
        {
            UsersCount = source.UsersCount,
            ActiveUsersCount = source.ActiveUsersCount,
            MatchesCount = source.MatchesCount,
            UpcomingMatchesCount = source.UpcomingMatchesCount,
            CancelledMatchesCount = source.CancelledMatchesCount,
            SportsCount = source.SportsCount,
            VenuesCount = source.VenuesCount,
            FreeVenuesCount = source.FreeVenuesCount,
            RatingsCount = source.RatingsCount,
            UpcomingMatches = source.UpcomingMatches
                .Select(UpcomingMatchToViewModel)
                .ToList()
        };

        return result;
    }

    /// <summary>Maps an upcoming match to its dashboard row, with a formatted start time.</summary>
    public AdminUpcomingMatchViewModel
        UpcomingMatchToViewModel(AdminUpcomingMatchResponseModel source)
    {
        var result = new AdminUpcomingMatchViewModel
        {
            Id = source.Id,
            Title = source.Title,
            SportName = source.SportName,
            VenueName = source.VenueName,
            City = source.City,
            StartsAt = $"{displayFormatter.ShortDate(source.Date)}, {displayFormatter.Time(source.StartsAt)}",
            Joined = source.Joined,
            MaxPlayers = source.MaxPlayers,
            Status = source.Status.ToString()
        };

        return result;
    }
}
