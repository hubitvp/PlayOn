using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Common.Helpers;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Match.ResponseModels;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;
using PlayOn.Web.ViewModels.Match;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Browsing, creating, editing and cancelling matches, and recording who attended them.
    /// </summary>
    public class MatchesController : BaseController
    {
        private readonly IMatchService matchService;
        private readonly ISportService sportService;
        private readonly IAttendanceService attendanceService;
        private readonly MatchDataBuilder matchDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="MatchesController"/> class.
        /// </summary>
        public MatchesController(
            IMatchService matchService,
            ISportService sportService,
            IAttendanceService attendanceService,
            MatchDataBuilder matchDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.matchService = matchService;
            this.sportService = sportService;
            this.attendanceService = attendanceService;
            this.matchDataBuilder = matchDataBuilder;
        }

        /// <summary>
        /// Searches and lists matches. When the filter is invalid an empty result is shown together
        /// with the filter options.
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult>
            Index(
                [FromQuery] MatchViewModel model,
                [FromQuery] PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                var optionsResponse = await matchService.GetOptionsAsync(null);

                if (optionsResponse.Status != ServiceStatus.Success)
                {
                    var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(optionsResponse.Status);
                    return ErrorView(errorViewModel);
                }

                var emptyPage = PageResult<MatchCardResponseModel>.EmptyPage();

                var invalidViewModel = matchDataBuilder.ToViewModel(model, emptyPage, optionsResponse.ResponseData);
                return View(invalidViewModel);
            }

            var searchRequestData = matchDataBuilder
                .MatchSearchToRequestData(model);

            var pageRequestData = matchDataBuilder
                .PageInputToPageRequestData(pageInputModel);

            var serviceResponse = await matchService
                .GetMainResponseModelAsync(searchRequestData, pageRequestData);

            if (serviceResponse.Status != ServiceStatus.Success
                && serviceResponse.Status != ServiceStatus.InvalidInput)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return ErrorView(errorViewModel);
            }

            AddServiceErrors(serviceResponse.Errors);

            var viewModel = matchDataBuilder.ToViewModel(model, serviceResponse.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Shows the details of a match. Redirects to the canonical URL when the slug is missing or
        /// outdated.
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult>
            Details(
                Guid id,
                string? slug)
        {
            var response = await matchService
                .GetDetailsAsync(
                    id,
                    IsUserAuthenticated() ? GetUserId() : null,
                    IsAdmin());

            if (!response.IsSuccess)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return ErrorView(errorViewModel);
            }

            var canonicalSlug = Slug.Create(response.ResponseData.Title);

            if ((slug ?? string.Empty) != canonicalSlug)
            {
                return RedirectToAction(
                    nameof(Details),
                    new { id, slug = canonicalSlug });
            }

            var viewModel = matchDataBuilder
                .MatchDetailsToViewModel(response.ResponseData, canonicalSlug);

            return View(viewModel);
        }

        /// <summary>
        /// Returns the player counts and the roster of a match as an HTML fragment, which the
        /// details page uses to refresh itself.
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> Roster(Guid id)
        {
            var response = await matchService
                .GetDetailsAsync(
                    id,
                    IsUserAuthenticated() ? GetUserId() : null,
                    IsAdmin());

            if (!response.IsSuccess)
            {
                return StatusCode(response.Status == ServiceStatus.NotFound
                    ? StatusCodes.Status404NotFound
                    : StatusCodes.Status500InternalServerError);
            }

            var viewModel = matchDataBuilder
                .MatchDetailsToViewModel(response.ResponseData, Slug.Create(response.ResponseData.Title));

            return PartialView("_PlayersPartial", viewModel);
        }

        /// <summary>
        /// Shows the form for editing a match. The service checks that the current user may manage
        /// the match.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            var response = await matchService
                .GetForEditAsync(id, GetUserId(), IsAdmin());

            if (!response.IsSuccess)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return ErrorView(errorViewModel);
            }

            var viewModel = matchDataBuilder
                .MatchEditToViewModel(response.ResponseData);

            return View(viewModel);
        }

        /// <summary>Saves the changes to a match and redirects to its details page.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, MatchEditViewModel model)
        {
            model.MatchId = id;

            if (!ModelState.IsValid)
            {
                return await ReturnInvalidEditViewAsync(model);
            }

            var requestData = matchDataBuilder
                .MatchEditToRequestData(model.MatchId, GetUserId(), IsAdmin(), model);

            var serviceResponse = await matchService.UpdateAsync(requestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidEditViewAsync(model);
            }

            if (serviceResponse.Status == ServiceStatus.Conflict)
            {
                return await ReturnConflictEditViewAsync(model);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return ErrorView(errorViewModel);
            }

            TempData["Success"] = "Match updated.";

            return RedirectToAction(
                nameof(Details),
                new { id = model.MatchId, slug = Slug.Create(model.Title) });
        }

        /// <summary>Shows the form for creating a match.</summary>
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var optionsResponse = await matchService.GetOptionsAsync(null);

            if (!optionsResponse.IsSuccess)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(optionsResponse.Status);
                return ErrorView(errorViewModel);
            }

            var viewModel = matchDataBuilder
                .ToViewModel(optionsResponse.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Creates a match organised by the current user and redirects to its details page.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(MatchCreateInputModel model)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidCreateViewAsync(model);
            }

            var requestData = matchDataBuilder
                .MatchCreateInputToRequestData(GetUserId(), model);

            var serviceResponse = await matchService.CreateAsync(requestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidCreateViewAsync(model);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return ErrorView(errorViewModel);
            }

            TempData["Success"] = "Your match is open. Other players can join now.";

            return RedirectToAction(
                nameof(Details),
                new { id = serviceResponse.ResponseData, slug = Slug.Create(model.Title) });
        }

        /// <summary>Shows the confirmation form for cancelling a match.</summary>
        [HttpGet]
        public async Task<IActionResult> Cancel(Guid id)
        {
            var serviceResponse = await matchService
                .GetForCancelAsync(id, GetUserId(), IsAdmin());

            if (!serviceResponse.IsSuccess)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return ErrorView(errorViewModel);
            }

            var viewModel = matchDataBuilder
                .MatchCancelToViewModel(id, serviceResponse.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Cancels the match with the given reason, notifies the players and redirects to the match
        /// details page.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            Cancel(
                Guid id,
                MatchCancelViewModel model)
        {
            model.MatchId = id;

            if (!ModelState.IsValid)
            {
                return await ReturnInvalidCancelViewAsync(model);
            }

            var requestData = matchDataBuilder
                .MatchCancelToRequestData(model.MatchId, GetUserId(), IsAdmin(), model);

            var serviceResponse = await matchService.CancelAsync(requestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidCancelViewAsync(model);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return ErrorView(errorViewModel);
            }

            TempData["Success"] = "The match was cancelled and the players were notified.";

            return RedirectToAction(nameof(Details), new { id = model.MatchId });
        }

        /// <summary>Shows the form for recording which players attended the match.</summary>
        [HttpGet]
        public async Task<IActionResult> Attendance(Guid id)
        {
            var response = await attendanceService
                .GetAsync(id, GetUserId(), IsAdmin());

            if (!response.IsSuccess)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return ErrorView(errorViewModel);
            }

            var viewModel = matchDataBuilder
                .AttendanceToViewModel(response.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Saves the attendance of the match, which makes it possible for the players to rate each
        /// other.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult>
            Attendance(
                Guid id,
                MatchAttendanceViewModel model)
        {
            model.MatchId = id;

            if (!ModelState.IsValid)
            {
                return await ReturnInvalidAttendanceViewAsync(model);
            }

            var requestData = matchDataBuilder
                .AttendanceToRequestData(model.MatchId, GetUserId(), IsAdmin(), model);

            var serviceResponse = await attendanceService.SubmitAsync(requestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidAttendanceViewAsync(model);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return ErrorView(errorViewModel);
            }

            TempData["Success"] = "Attendance saved. Players can now rate each other.";

            return RedirectToAction(nameof(Details), new { id = model.MatchId });
        }

        /// <summary>
        /// Redisplays the edit form with the submitted values after reloading its read-only display
        /// data.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidEditViewAsync(MatchEditViewModel model)
        {
            var displayData = await matchService.GetEditDisplayDataAsync(model.MatchId, GetUserId(), IsAdmin());

            if (displayData.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(displayData.Status);
                return ErrorView(errorViewModel);
            }

            matchDataBuilder.MatchEditApplyDisplayData(model, displayData.ResponseData);

            return View(model);
        }

        /// <summary>
        /// Redisplays the edit form after someone else changed the match while it was being edited.
        /// The submitted values are kept and the form gets the current row version, so that saving
        /// again knowingly overwrites the other change.
        /// </summary>
        private async Task<IActionResult> ReturnConflictEditViewAsync(MatchEditViewModel model)
        {
            var current = await matchService.GetForEditAsync(model.MatchId, GetUserId(), IsAdmin());

            if (!current.IsSuccess)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(current.Status);
                return ErrorView(errorViewModel);
            }

            // The hidden field would otherwise show the old value that was posted.
            ModelState.Remove(nameof(model.RowVersion));
            model.RowVersion = current.ResponseData.RowVersion;

            ModelState.AddModelError(
                string.Empty,
                "Someone else changed this match while you were editing it. Your changes are still in " +
                "the form. Check them and save again to replace the other change.");

            matchDataBuilder.MatchEditApplyDisplayData(model, current.ResponseData);

            return View(model);
        }

        /// <summary>
        /// Redisplays the create form with the submitted values and the sport, court and venue
        /// options.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidCreateViewAsync(MatchCreateInputModel model)
        {
            var optionsResponse = await matchService.GetOptionsAsync(null);

            if (optionsResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(optionsResponse.Status);
                return ErrorView(errorViewModel);
            }

            matchDataBuilder.EmbedOptionsToViewModel(model, optionsResponse.ResponseData);

            return View(model);
        }

        /// <summary>
        /// Redisplays the cancel form with the submitted values after reloading its read-only
        /// display data.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidCancelViewAsync(MatchCancelViewModel model)
        {
            var cancelData = await matchService.GetForCancelAsync(model.MatchId, GetUserId(), IsAdmin());

            if (cancelData.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(cancelData.Status);
                return ErrorView(errorViewModel);
            }

            matchDataBuilder.MatchCancelApplyDisplayData(model, cancelData.ResponseData);

            return View(model);
        }

        /// <summary>
        /// Redisplays the attendance form with the submitted values after reloading its read-only
        /// display data.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidAttendanceViewAsync(MatchAttendanceViewModel model)
        {
            var attendanceData = await attendanceService.GetAsync(model.MatchId, GetUserId(), IsAdmin());

            if (attendanceData.Status != ServiceStatus.Success)
            {
                var errorViewModel = matchDataBuilder.ServiceStatusToErrorViewModel(attendanceData.Status);
                return ErrorView(errorViewModel);
            }

            matchDataBuilder.AttendanceApplyDisplayData(model, attendanceData.ResponseData);

            return View(model);
        }
    }
}