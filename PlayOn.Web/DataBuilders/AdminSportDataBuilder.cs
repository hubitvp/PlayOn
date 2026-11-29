using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminSports.RequestData;
using PlayOn.Services.Data.AdminSports.ResponseModels;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Maps between the sport administration view models and the sport administration service models.
/// </summary>
public class AdminSportDataBuilder : AdminDataBuilder
{
    /// <summary>Maps the sport search filter to the query request of the service.</summary>
    public AdminSportQueryRequestData
        SportQueryToRequestData(AdminSportSearchInputModel input)
    {
        var result = new AdminSportQueryRequestData
        {
            Search = input.Search,
        };

        return result;
    }

    /// <summary>Maps a page of sports and the search filter to the sport list view model.</summary>
    public AdminSportListViewModel
        SportListToViewModel(
            PageResult<AdminSportResponseModel> servicePage,
            AdminSportSearchInputModel input)
    {

        var targetPage = PageResultToViewModel(servicePage, SportToViewModel);

        var result = new AdminSportListViewModel
        {
            Search = input.Search,
            Page = targetPage,
        };

        return result;
    }

    /// <summary>
    /// Maps a sport to a list row. A sport can only be deleted when it has no courts, matches or
    /// player preferences.
    /// </summary>
    public AdminSportItemViewModel
        SportToViewModel(AdminSportResponseModel source)
    {
        var result = new AdminSportItemViewModel
        {
            Id = source.Id,
            Name = source.Name,
            IconCss = source.Icon.ToCssClass(),
            DefaultMinPlayers = source.DefaultMinPlayers,
            DefaultMaxPlayers = source.DefaultMaxPlayers,
            CourtsCount = source.CourtsCount,
            MatchesCount = source.MatchesCount,
            PreferencesCount = source.PreferencesCount,
            CanDelete = source.CourtsCount == 0
                        && source.MatchesCount == 0
                        && source.PreferencesCount == 0
        };

        return result;
    }

    /// <summary>Maps a sport to the edit form.</summary>
    public AdminSportFormViewModel
        SportToFormViewModel(AdminSportEditResponseModel source)
    {
        var result = new AdminSportFormViewModel
        {
            Id = source.Id,
            Name = source.Name,
            Icon = source.Icon,
            DefaultMinPlayers = source.DefaultMinPlayers,
            DefaultMaxPlayers = source.DefaultMaxPlayers
        };

        return result;
    }

    /// <summary>Maps the submitted sport form to the create request of the service.</summary>
    public AdminSportCreateRequestData
        SportFormToCreateRequestData(AdminSportFormViewModel source)
    {
        var result = new AdminSportCreateRequestData
        {
            Name = source.Name,
            Icon = source.Icon,
            DefaultMinPlayers = source.DefaultMinPlayers,
            DefaultMaxPlayers = source.DefaultMaxPlayers
        };

        return result;
    }

    /// <summary>Maps the submitted sport form to the update request of the service.</summary>
    public AdminSportUpdateRequestData
        SportFormToUpdateRequestData(Guid sportId, AdminSportFormViewModel source)
    {
        var result = new AdminSportUpdateRequestData
        {
            SportId = sportId,
            Name = source.Name,
            Icon = source.Icon,
            DefaultMinPlayers = source.DefaultMinPlayers,
            DefaultMaxPlayers = source.DefaultMaxPlayers
        };

        return result;
    }
}
