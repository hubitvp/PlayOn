using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;
using System.ComponentModel.DataAnnotations;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Lets players join and leave matches and lists the matches of the current user.
    /// </summary>
    public class ParticipationController : BaseController
    {
        private readonly IParticipationService participationService;
        private readonly ParticipationDataBuilder participationDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="ParticipationController"/> class.
        /// </summary>
        public ParticipationController(
            IParticipationService participationService,
            ParticipationDataBuilder participationDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.participationService = participationService;
            this.participationDataBuilder = participationDataBuilder;
        }

        /// <summary>
        /// Shows the matches of the current user on the selected tab. An undefined tab value falls
        /// back to the Upcoming tab.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult>
            Mine(
                [FromQuery] PageInputModel pageInputModel,
                MyMatchesTab tab = MyMatchesTab.Upcoming)
        {
            if (!Enum.IsDefined(tab))
            {
                tab = MyMatchesTab.Upcoming;
            }

            if (!ModelState.IsValid)
            {
                return await ReturnInvalidMineViewAsync(pageInputModel, tab);
            }

            var matchesRequestData = participationDataBuilder
                .MyMatchesToRequestData(GetUserId(), tab);

            var pageRequestData = participationDataBuilder
                .PageInputToPageRequestData(pageInputModel);

            var response = await participationService
                .GetSinglePageAsync(matchesRequestData, pageRequestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return await ReturnInvalidMineViewAsync(pageInputModel, tab);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = participationDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return ErrorView(errorViewModel);
            }

            var viewModel = participationDataBuilder
                .MyMatchesToViewModel(tab, response.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Joins the current user to the match (or to its waiting list when it is full) and
        /// redirects to the match details page with a status message.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            Join(
                Guid id,
                string? slug)
        {
            var requestData = participationDataBuilder
                .ParticipationToRequestData(id, GetUserId());

            var response = await participationService.JoinAsync(requestData);

            if (response.Status != ServiceStatus.Success)
            {
                return RedirectWithError(id, slug, null, response.Status, response.Errors);
            }

            TempData["Success"] = participationDataBuilder
                .JoinToMessage(response.ResponseData);

            return RedirectToAction("Details", "Matches", new { id, slug });
        }

        /// <summary>
        /// Removes the current user from the match. Redirects to <c>returnUrl</c> when it is a
        /// local URL, otherwise to the match details page.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            Leave(
                Guid id,
                string? slug,
                string? returnUrl)
        {
            var requestData = participationDataBuilder
                .ParticipationToRequestData(id, GetUserId());

            var response = await participationService.LeaveAsync(requestData);

            if (response.Status != ServiceStatus.Success)
            {
                return RedirectWithError(id, slug, returnUrl, response.Status, response.Errors);
            }

            TempData["Success"] = participationDataBuilder
                .LeaveToMessage(response.ResponseData);

            return RedirectAfterAction(id, slug, returnUrl);
        }

        /// <summary>
        /// Redirects to <c>returnUrl</c> when it is a local URL, otherwise to the match details page.
        /// </summary>
        private IActionResult RedirectAfterAction(Guid id, string? slug, string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Details", "Matches", new { id, slug });
        }

        /// <summary>
        /// Handles a failed join or leave. A problem the user can act on (a full match, a late
        /// change, a change made by someone else) is shown as a message on the page they came from.
        /// A missing match or a missing permission shows the error page.
        /// </summary>
        private IActionResult RedirectWithError(
            Guid id,
            string? slug,
            string? returnUrl,
            ServiceStatus status,
            IEnumerable<ValidationResult>? errors)
        {
            var errorViewModel = participationDataBuilder.ServiceStatusToErrorViewModel(status);

            if (status is ServiceStatus.NotFound or ServiceStatus.Forbidden)
            {
                return ErrorView(errorViewModel);
            }

            var serviceMessage = errors?
                .Select(error => error.ErrorMessage)
                .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message));

            TempData["Error"] = serviceMessage ?? errorViewModel.Message;

            return RedirectAfterAction(id, slug, returnUrl);
        }

        /// <summary>
        /// Rebuilds the "my matches" view after the paging input failed validation.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidMineViewAsync(
            PageInputModel pageInputModel,
            MyMatchesTab tab)
        {
            var matchesRequestData = participationDataBuilder
                .MyMatchesToRequestData(GetUserId(), tab);

            var pageRequestData = participationDataBuilder
                .PageInputToPageRequestData(pageInputModel);

            var response = await participationService
                .GetSinglePageAsync(matchesRequestData, pageRequestData);

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = participationDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return ErrorView(errorViewModel);
            }

            var viewModel = participationDataBuilder
                .MyMatchesToViewModel(tab, response.ResponseData);

            return View(nameof(Mine), viewModel);
        }
    }
}