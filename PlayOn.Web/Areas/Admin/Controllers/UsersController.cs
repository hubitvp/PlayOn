using Microsoft.AspNetCore.Mvc;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.Areas.Admin.Controllers
{
    /// <summary>Administration of user accounts: activation and administrator rights.</summary>
    public class UsersController : AdminBaseController
    {
        private readonly IAdminUserService userService;
        private readonly AdminUserDataBuilder userDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="UsersController"/> class.
        /// </summary>
        public UsersController(
            IAdminUserService userService,
            AdminUserDataBuilder userDataBuilder)
        {
            this.userService = userService;
            this.userDataBuilder = userDataBuilder;
        }

        /// <summary>Shows one page of users that match the search filter.</summary>
        [HttpGet]
        public async Task<IActionResult>
            Index(
                [FromQuery] AdminUserSearchInputModel input,
                [FromQuery] PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidIndexViewAsync(input);
            }

            var requestData = userDataBuilder.UserQueryToRequestData(input);

            var pageRequestData = userDataBuilder.PageInputToPageRequestData(pageInputModel);

            var response = await userService.GetUsersAsync(requestData, pageRequestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return await ReturnInvalidIndexViewAsync(input);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = userDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = userDataBuilder.UserListToViewModel(response.ResponseData, input, GetUserId());

            return View(viewModel);
        }

        /// <summary>
        /// Activates or deactivates a user account and returns to the list with the same filter and
        /// page. The id of the acting administrator is passed to the service.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            SetActive(
                Guid id,
                bool isActive,
                AdminUserSearchInputModel filter,
                PageInputModel pageInputModel)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = userDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var requestData = userDataBuilder.UserStatusToRequestData(id, GetUserId(), isActive);

            var response = await userService.SetActiveAsync(requestData);

            if (!response.IsSuccess)
            {
                var errorViewModel = userDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = isActive
                ? "The account was activated."
                : "The account was deactivated.";

            return RedirectToAction(nameof(Index), new { filter.Search, filter.Status, page = pageInputModel.PageNumber });
        }

        /// <summary>
        /// Grants or removes the administrator role of a user and returns to the list with the same
        /// filter and page. The id of the acting administrator is passed to the service.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            SetAdministrator(
                Guid id,
                bool isAdministrator,
                AdminUserSearchInputModel filter,
                PageInputModel pageInputModel)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = userDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var requestData = userDataBuilder.UserRoleToRequestData(id, GetUserId(), isAdministrator);

            var response = await userService.SetAdministratorAsync(requestData);

            if (!response.IsSuccess)
            {
                var errorViewModel = userDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = isAdministrator
                ? "The user is now an administrator."
                : "Administrator rights were removed.";

            return RedirectToAction(nameof(Index), new { filter.Search, filter.Status, page = pageInputModel.PageNumber });

        }

        /// <summary>
        /// Rebuilds the user list view after the search filter failed validation.
        /// </summary>
        private async Task<IActionResult>
            ReturnInvalidIndexViewAsync(AdminUserSearchInputModel input)
        {
            var requestData = userDataBuilder.UserQueryToRequestData(input);

            var response = await userService.GetUsersAsync(requestData, new PageRequestData());

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = userDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = userDataBuilder.UserListToViewModel(response.ResponseData, input, GetUserId());

            return View(nameof(Index), viewModel);
        }

        //private IActionResult RedirectToIndex(AdminUserSearchInputModel filter)
        //{
        //    return RedirectToAction(nameof(Index), new { filter.Search, filter.Status, page = filter.Page });
        //}
    }
}