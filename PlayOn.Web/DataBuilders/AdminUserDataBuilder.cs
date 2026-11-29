using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminUsers.RequestData;
using PlayOn.Services.Data.AdminUsers.ResponseModels;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Maps between the user administration view models and the user administration service models.
/// </summary>
public class AdminUserDataBuilder : AdminDataBuilder
{
    /// <summary>Maps the user search filter to the query request of the service.</summary>
    public AdminUserQueryRequestData
        UserQueryToRequestData(
            AdminUserSearchInputModel input)
    {
        var result = new AdminUserQueryRequestData
        {
            Search = input.Search,
            Status = input.Status,
        };

        return result;
    }

    /// <summary>Creates the request for activating or deactivating a user.</summary>
    public AdminUserStatusRequestData
        UserStatusToRequestData(Guid userId, Guid actorId, bool isActive)
    {
        var result = new AdminUserStatusRequestData
        {
            UserId = userId,
            ActorId = actorId,
            IsActive = isActive
        };

        return result;
    }

    /// <summary>Creates the request for granting or removing the administrator role.</summary>
    public AdminUserRoleRequestData
        UserRoleToRequestData(Guid userId, Guid actorId, bool isAdministrator)
    {
        var result = new AdminUserRoleRequestData
        {
            UserId = userId,
            ActorId = actorId,
            IsAdministrator = isAdministrator
        };

        return result;
    }

    /// <summary>Maps a page of users and the search filter to the user list view model.</summary>
    public AdminUserListViewModel
        UserListToViewModel(
            PageResult<AdminUserResponseModel> servicePage,
            AdminUserSearchInputModel input,
            Guid currentUserId)
    {

        var targetPage = PageResultToViewModel(servicePage, x =>
        {
            return UserToViewModel(x, currentUserId);
        });

        var result = new AdminUserListViewModel
        {
            Search = input.Search,
            Status = input.Status,
            Page = targetPage,
        };

        return result;
    }


    /// <summary>
    /// Maps a user to a list row. The row of the current user is marked, and a missing reliability
    /// score is shown as a dash.
    /// </summary>
    public AdminUserItemViewModel
        UserToViewModel(AdminUserResponseModel source, Guid currentUserId)
    {
        var result = new AdminUserItemViewModel
        {
            Id = source.Id,
            DisplayName = source.DisplayName,
            Email = source.Email ?? string.Empty,
            City = source.City,
            IsActive = source.IsActive,
            IsAdministrator = source.IsAdministrator,
            IsCurrentUser = source.Id == currentUserId,
            MatchesPlayed = source.MatchesPlayed,
            Reliability = source.ReliabilityScore is int score ? $"{score}%" : "-"
        };

        return result;
    }
}
