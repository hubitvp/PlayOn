using Microsoft.AspNetCore.Mvc;
using PlayOn.Services.Contracts;
using System.Security.Claims;

namespace PlayOn.Web.ViewComponents
{
    /// <summary>
    /// View component that renders the notification bell with the unread notification count of the
    /// current user.
    /// </summary>
    public class NotificationBellViewComponent : ViewComponent
    {
        private readonly INotificationService notificationService;

        /// <summary>
        /// Initializes a new instance of the <see cref="NotificationBellViewComponent"/> class.
        /// </summary>
        public NotificationBellViewComponent(INotificationService notificationService)
        {
            this.notificationService = notificationService;
        }

        /// <summary>
        /// Renders the bell. The count is 0 when the user is not signed in or the count cannot be
        /// loaded.
        /// </summary>
        public async Task<IViewComponentResult> InvokeAsync()
        {
            var hasUserId = Guid.TryParse(
                UserClaimsPrincipal.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId);

            if (!hasUserId)
            {
                return View(0);
            }

            var response = await notificationService.GetUnreadCountAsync(userId);
            var unreadCount = response.IsSuccess ? response.ResponseData : 0;

            return View(unreadCount);
        }
    }
}