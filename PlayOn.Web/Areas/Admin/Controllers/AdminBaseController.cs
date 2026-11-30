using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.ViewModels.Error;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace PlayOn.Web.Areas.Admin.Controllers
{
    /// <summary>
    /// Base class of the Administration area controllers. Restricted to users in the Administrator
    /// role.
    /// </summary>
    [Area("Admin")]
    [Authorize(Roles = RoleNames.Administrator)]
    public abstract class AdminBaseController : Controller
    {
        /// <summary>
        /// Gets the id of the current administrator, or <see cref="Guid.Empty"/> when it cannot be
        /// determined.
        /// </summary>
        protected Guid GetUserId()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(userId, out var parsed) ? parsed : Guid.Empty;
        }


        /// <summary>
        /// Returns the shared error view
        /// </summary>
        protected virtual ViewResult ErrorView(ErrorViewModel model)
        {
            return View("Error", model);
        }

        /// <summary>
        /// Copies the validation errors returned by a service into <c>ModelState</c>. Errors
        /// without a member name are added at model level.
        /// </summary>
        protected void AddServiceErrors(IEnumerable<ValidationResult> errors)
        {
            foreach (var error in errors)
            {
                var message = error.ErrorMessage ?? "Input data is not correct.";

                var members = error.MemberNames.Any() ? error.MemberNames : [string.Empty];

                foreach (var member in members)
                {
                    ModelState.AddModelError(member, message);
                }
            }
        }
    }
}