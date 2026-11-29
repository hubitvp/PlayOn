using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Lists the notifications of the current user and lets them mark notifications as read.
    /// </summary>
    public class NotificationsController : BaseController
    {
        private readonly INotificationService notificationService;
        private readonly NotificationDataBuilder notificationDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="NotificationsController"/> class.
        /// </summary>
        public NotificationsController(
            INotificationService notificationService,
            NotificationDataBuilder notificationDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.notificationService = notificationService;
            this.notificationDataBuilder = notificationDataBuilder;
        }

        /// <summary>Shows one page of the notifications of the current user.</summary>
        [HttpGet]
        public async Task<IActionResult> Index([FromQuery] PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidIndexViewAsync(pageInputModel);
            }

            var userId = GetUserId();
            var pageRequestData = notificationDataBuilder.PageInputToPageRequestData(pageInputModel);
            var serviceResponse = await notificationService.GetMainResponseModelAsync(userId, pageRequestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidIndexViewAsync(pageInputModel);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = notificationDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = notificationDataBuilder
                .NotificationListToViewModel(serviceResponse.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Marks a notification as read and redirects to the related match, or back to the list
        /// when the notification has no match.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Read(Guid id)
        {
            var response = await notificationService.MarkAsReadAsync(GetUserId(), id);

            if (!response.IsSuccess)
            {
                var errorViewModel = notificationDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            if (response.ResponseData.MatchId is Guid matchId)
            {
                return RedirectToAction("Details", "Matches", new { id = matchId });
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Marks all notifications of the current user as read and redirects to the list.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReadAll()
        {
            var response = await notificationService.MarkAllAsReadAsync(GetUserId());

            if (!response.IsSuccess)
            {
                var errorViewModel = notificationDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Rebuilds the notification list view after the paging input failed validation.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidIndexViewAsync(PageInputModel pageInputModel)
        {
            var userId = GetUserId();
            var pageRequestData = notificationDataBuilder.PageInputToPageRequestData(pageInputModel);
            var serviceResponse = await notificationService.GetMainResponseModelAsync(userId, pageRequestData);

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = notificationDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = notificationDataBuilder
                .NotificationListToViewModel(serviceResponse.ResponseData);

            return View(viewModel);
        }
    }
}