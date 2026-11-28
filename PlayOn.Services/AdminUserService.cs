using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Data.RepositoryContract;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminUsers.RequestData;
using PlayOn.Services.Data.AdminUsers.ResponseModels;
using PlayOn.Services.DataBuilders;

namespace PlayOn.Services
{
    /// <summary>
    /// Implements administrative management operations for users.
    /// </summary>
    public class AdminUserService : IAdminUserService
    {
        private readonly IRepository<ApplicationUser> userRepository;
        private readonly IRepository<ApplicationRole> roleRepository;
        private readonly IRepository<IdentityUserRole<Guid>> userRoleRepository;
        private readonly UserManager<ApplicationUser> userManager;

        /// <summary>
        /// Initializes a new instance of the <see cref="AdminUserService"/> class.
        /// </summary>
        /// <param name="userRepository">The user repository.</param>
        /// <param name="roleRepository">The role repository.</param>
        /// <param name="userRoleRepository">The user-role link repository.</param>
        /// <param name="userManager">The identity user manager.</param>
        public AdminUserService(
            IRepository<ApplicationUser> userRepository,
            IRepository<ApplicationRole> roleRepository,
            IRepository<IdentityUserRole<Guid>> userRoleRepository,
            UserManager<ApplicationUser> userManager)
        {
            this.userRepository = userRepository;
            this.roleRepository = roleRepository;
            this.userRoleRepository = userRoleRepository;
            this.userManager = userManager;
        }

        /// <summary>
        /// Gets users filtered by an optional search term (name, city or email) and an active/inactive status, ordered by display name, and marks which are administrators.
        /// </summary>
        /// <param name="inputRequestData">The search term and status filter.</param>
        /// <param name="pageRequestData">The requested page number and page size.</param>
        /// <returns>A page of users, or a failure response when the request or status filter is invalid.</returns>
        public async Task<ServiceResponse<PageResult<AdminUserResponseModel>>>
            GetUsersAsync(
                AdminUserQueryRequestData inputRequestData,
                PageRequestData pageRequestData)
        {
            ArgumentNullException.ThrowIfNull(inputRequestData);

            var errors = ServiceRequestDataValidator.Validate(inputRequestData);
            if (errors.Any())
            {
                return ServiceResponse<PageResult<AdminUserResponseModel>>.Failure(errors);
            }

            if (!Enum.IsDefined(inputRequestData.Status))
            {
                return ServiceResponse<PageResult<AdminUserResponseModel>>.Failure(
                    ValidationMessages.InvalidStatusFilter,
                    nameof(inputRequestData.Status));
            }

            var query = userRepository.Query();

            var term = inputRequestData.Search?.Trim();
            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(x =>
                    x.DisplayName.Contains(term)
                    || x.City.Contains(term)
                    || (x.Email != null && x.Email.Contains(term)));
            }

            query = inputRequestData.Status switch
            {
                UserStatusFilter.Active => query.Where(x => x.IsActive),
                UserStatusFilter.Inactive => query.Where(x => !x.IsActive),
                _ => query
            };

            var totalCount = await query.CountAsync();

            var pageInfo = new PageInfo(
                pageRequestData.PageNumber,
                pageRequestData.PageSize,
                totalCount);

            var rows = await query
                .OrderBy(x => x.DisplayName)
                .ThenBy(x => x.Id)
                .Skip((pageInfo.PageNumber - 1) * pageInfo.PageSize)
                .Take(pageInfo.PageSize)
                .Select(AdminUserDataBuilder.UserProjection())
                .ToListAsync();

            var administratorIds = await GetAdministratorIdsAsync(rows.Select(x => x.Id).ToList());

            var items = rows
                .Select(x => AdminUserDataBuilder.UserToResponseModel(x, administratorIds.Contains(x.Id)))
                .ToList();

            var page = new PageResult<AdminUserResponseModel>(items, pageInfo);

            return ServiceResponse<PageResult<AdminUserResponseModel>>.Success(page);
        }

        /// <summary>
        /// Activates or deactivates a user. Administrators cannot deactivate themselves, and deactivation also refreshes the security stamp to invalidate existing sign-ins.
        /// </summary>
        /// <param name="request">The target user, the desired active state and the acting administrator.</param>
        /// <returns>The user identifier (also when nothing changed), a not-found response when the user does not exist, a conflict response for self-deactivation, or a failure response when validation fails.</returns>
        public async Task<ServiceResponse<Guid>>
            SetActiveAsync(AdminUserStatusRequestData request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var errors = ServiceRequestDataValidator.Validate(request);
            if (errors.Any())
            {
                return ServiceResponse<Guid>.Failure(errors);
            }

            if (request.UserId == Guid.Empty)
            {
                return ServiceResponse<Guid>.NotFound();
            }

            if (!request.IsActive && request.UserId == request.ActorId)
            {
                return ServiceResponse<Guid>.Conflict(AdminUserMessages.CannotDeactivateSelf);
            }

            var user = await userRepository
                .Query(asNoTracking: false)
                .SingleOrDefaultAsync(x => x.Id == request.UserId);

            if (user == null)
            {
                return ServiceResponse<Guid>.NotFound();
            }

            if (user.IsActive == request.IsActive)
            {
                return ServiceResponse<Guid>.Success(user.Id);
            }

            user.IsActive = request.IsActive;

            await userRepository.SaveChangesAsync();

            if (!request.IsActive)
            {
                // Signs the user out everywhere the next time the cookie is validated.
                await userManager.UpdateSecurityStampAsync(user);
            }

            return ServiceResponse<Guid>.Success(user.Id);
        }

        /// <summary>
        /// Grants or revokes the administrator role for a user. Administrators cannot remove their own rights.
        /// </summary>
        /// <param name="request">The target user, the desired administrator state and the acting administrator.</param>
        /// <returns>The user identifier (also when nothing changed), a not-found response when the user does not exist, or a conflict response for self-removal or when the role change fails, or a failure response when validation fails.</returns>
        public async Task<ServiceResponse<Guid>>
            SetAdministratorAsync(AdminUserRoleRequestData request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var errors = ServiceRequestDataValidator.Validate(request);
            if (errors.Any())
            {
                return ServiceResponse<Guid>.Failure(errors);
            }

            if (request.UserId == Guid.Empty)
            {
                return ServiceResponse<Guid>.NotFound();
            }

            if (!request.IsAdministrator && request.UserId == request.ActorId)
            {
                return ServiceResponse<Guid>.Conflict(AdminUserMessages.CannotRemoveOwnAdminRights);
            }

            var user = await userManager.FindByIdAsync(request.UserId.ToString());

            if (user == null)
            {
                return ServiceResponse<Guid>.NotFound();
            }

            var isAdministrator = await userManager.IsInRoleAsync(user, RoleNames.Administrator);

            if (isAdministrator == request.IsAdministrator)
            {
                return ServiceResponse<Guid>.Success(user.Id);
            }

            var result = request.IsAdministrator
                ? await userManager.AddToRoleAsync(user, RoleNames.Administrator)
                : await userManager.RemoveFromRoleAsync(user, RoleNames.Administrator);

            if (!result.Succeeded)
            {
                var message = string.Join(TextSeparators.Space, result.Errors.Select(x => x.Description));

                return ServiceResponse<Guid>.Conflict(message);
            }

            return ServiceResponse<Guid>.Success(user.Id);
        }

        /// <summary>
        /// Finds which of the given users hold the administrator role.
        /// </summary>
        /// <param name="userIds">The user identifiers to check.</param>
        /// <returns>The set of identifiers that are administrators; empty when no ids are given or the role does not exist.</returns>
        private async Task<HashSet<Guid>> GetAdministratorIdsAsync(IReadOnlyCollection<Guid> userIds)
        {
            if (userIds.Count == 0)
            {
                return [];
            }

            var administratorRoleId = await roleRepository
                .Query()
                .Where(x => x.Name == RoleNames.Administrator)
                .Select(x => (Guid?)x.Id)
                .SingleOrDefaultAsync();

            if (administratorRoleId == null)
            {
                return [];
            }

            var roleId = administratorRoleId.Value;

            var ids = await userRoleRepository
                .Query()
                .Where(x => x.RoleId == roleId && userIds.Contains(x.UserId))
                .Select(x => x.UserId)
                .ToListAsync();

            return ids.ToHashSet();
        }
    }
}