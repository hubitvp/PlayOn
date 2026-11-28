using PlayOn.Common.Helpers;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminSports.RequestData;
using PlayOn.Services.Data.AdminSports.ResponseModels;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.DataBuilders;

public class AdminSportDataBuilder : AdminDataBuilder
{
    public AdminSportQueryRequestData
        SportQueryToRequestData(AdminSportSearchInputModel input)
    {
        var result = new AdminSportQueryRequestData
        {
            Search = input.Search,
        };

        return result;
    }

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
