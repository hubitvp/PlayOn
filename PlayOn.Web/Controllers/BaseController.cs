using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Data.Models;
using PlayOn.Web.ViewModels.Error;
using System.ComponentModel.DataAnnotations;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Base class of the site's MVC controllers. Requires a signed-in user unless an action opts
    /// out with <c>[AllowAnonymous]</c> and provides helpers for the current user and for service
    /// validation errors.
    /// </summary>
    [Authorize]
    public abstract class BaseController : Controller
    {
        private readonly UserManager<ApplicationUser> userManager;
        /// <summary>Initializes a new instance of the <see cref="BaseController"/> class.</summary>
        protected BaseController(UserManager<ApplicationUser> userManager)
        {
            this.userManager = userManager;
        }

        /// <summary>
        /// Gets the id of the current user, or <see cref="Guid.Empty"/> when it cannot be
        /// determined.
        /// </summary>
        protected virtual Guid GetUserId()
        {
            string? userId = userManager.GetUserId(User);

            if (Guid.TryParse(userId, out var parsedUserId))
            {
                return parsedUserId;
            }

            return Guid.Empty;
        }

        /// <summary>Gets a value indicating whether the current user is signed in.</summary>
        protected virtual bool IsUserAuthenticated()
        {
            return User.Identity?.IsAuthenticated ?? false;
        }

        /// <summary>Gets a value indicating whether the current user is an administrator.</summary>
        protected virtual bool IsAdmin()
        {
            return User.IsInRole(RoleNames.Administrator);
        }

        /// <summary>
        /// Returns the shared error view
        /// </summary>
        protected virtual ViewResult ErrorView(ErrorViewModel model)
        {
            return View("Error", model);
        }

        /// <summary>
        /// Copies the validation errors returned by a service into <c>ModelState</c>, keyed by
        /// member name, so that they are shown next to the matching form fields.
        /// </summary>
        protected virtual void AddServiceErrors(IEnumerable<ValidationResult> errors)
        {
            foreach (var error in errors)
            {
                var message = error.ErrorMessage ?? "Input data is not correct.";

                foreach (var member in error.MemberNames)
                {
                    ModelState.AddModelError(member, message);
                }
            }
        }
    }
}
