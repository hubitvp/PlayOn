
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Web.Controllers;

namespace PlayOn.Web.ApiControllers
{
    /// <summary>
    /// JSON API for notifications, served under <c>api/notifications</c> to signed-in users only.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/notifications")]
    public class NotificationsApiController : BaseController
    {
        private readonly INotificationService notificationService;

        /// <summary>
        /// Initializes a new instance of the <see cref="NotificationsApiController"/> class.
        /// </summary>
        public NotificationsApiController(
            INotificationService notificationService,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.notificationService = notificationService;
        }

        /// <summary>
        /// Returns the unread notification count of the current user as <c>{ unread }</c>, or a 400
        /// response when the count cannot be retrieved.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetLatest()
        {
            var userId = GetUserId();

            var response = await notificationService.GetUnreadCountAsync(userId);

            if (!response.IsSuccess)
            {
                return BadRequest();
            }

            return Ok(new
            {
                unread = response.ResponseData
            });
        }

    }
}
