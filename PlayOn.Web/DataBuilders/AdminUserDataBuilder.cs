using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminUsers.RequestData;
using PlayOn.Services.Data.AdminUsers.ResponseModels;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.DataBuilders;

public class AdminUserDataBuilder : AdminDataBuilder
{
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
