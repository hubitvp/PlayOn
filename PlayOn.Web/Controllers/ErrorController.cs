
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Web.ViewModels.Error;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Renders friendly error pages for HTTP status codes and unhandled exceptions. Open to
    /// anonymous users.
    /// </summary>
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public class ErrorController : Controller
    {
        /// <summary>
        /// Renders the error page for the given status code: 404 and 500 have dedicated views,
        /// every other code uses the generic error view. A code outside 400-599, which cannot come
        /// from the status code middleware, is treated as a 500.
        /// </summary>
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Index(int statusCode = StatusCodes.Status500InternalServerError)
        {
            if (statusCode is < 400 or > 599)
            {
                statusCode = StatusCodes.Status500InternalServerError;
            }

            return statusCode switch
            {
                StatusCodes.Status404NotFound =>
                    NotFoundError(),

                StatusCodes.Status500InternalServerError =>
                    InternalServerError(),

                _ => OtherError(statusCode)
            };
        }

        /// <summary>
        /// Fallback for unhandled exceptions. Renders the 500 error page. It has no HTTP verb
        /// restriction because the exception handler re-runs the failed request with its original
        /// method, which is often POST.
        /// </summary>
        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Default()
        {
            return InternalServerError();
        }

        /// <summary>Renders the 404 page with a 404 response status.</summary>
        private IActionResult NotFoundError()
        {
            Response.StatusCode = StatusCodes.Status404NotFound;

            var model = new ErrorViewModel
            {
                Code = StatusCodes.Status404NotFound,
                Title = "The play has moved",
                Message = "We searched the whole field, but the page you requested is not here."
            };

            return View("NotFoundError404", model);
        }

        /// <summary>Renders the 500 page with a 500 response status.</summary>
        private IActionResult InternalServerError()
        {
            Response.StatusCode =
                StatusCodes.Status500InternalServerError;

            var model = new ErrorViewModel
            {
                Code = StatusCodes.Status500InternalServerError,
                Title = "The scoreboard is offline",
                Message = "Something went wrong on our side. Please try again in a moment."
            };

            return View("InternalError500", model);
        }

        /// <summary>Renders the generic error page with the given response status code.</summary>
        private IActionResult OtherError(int statusCode)
        {
            Response.StatusCode = statusCode;

            var model = new ErrorViewModel
            {
                Code = statusCode,
                Title = "Error",
                Message = "An error occurred while processing your request."
            };

            return View("Error", model);
        }
    }
}
