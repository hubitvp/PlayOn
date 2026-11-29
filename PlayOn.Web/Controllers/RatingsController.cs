using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels.Ratings;

namespace PlayOn.Web.Controllers
{
    /// <summary>Lets players rate the other participants of a match they played in.</summary>
    public class RatingsController : BaseController
    {
        private readonly IRatingService ratingService;
        private readonly RatingDataBuilder ratingDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="RatingsController"/> class.
        /// </summary>
        public RatingsController(
            IRatingService ratingService,
            RatingDataBuilder ratingDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.ratingService = ratingService;
            this.ratingDataBuilder = ratingDataBuilder;
        }

        /// <summary>Shows the rating form for the given match.</summary>
        [HttpGet]
        public async Task<IActionResult> Create(Guid matchId)
        {
            if (matchId == Guid.Empty)
            {
                var emptyIdError = ratingDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await ratingService.GetFormAsync(matchId, GetUserId());

            if (!response.IsSuccess)
            {
                var errorViewModel = ratingDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = ratingDataBuilder.RatingFormToViewModel(response.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Submits the ratings of the current user and returns to the match details page.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(RatingFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidCreateViewAsync(model);
            }

            var requestData = ratingDataBuilder
                .RatingFormToRequestData(GetUserId(), model);

            var response = await ratingService.SubmitAsync(requestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return await ReturnInvalidCreateViewAsync(model);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = ratingDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "Thank you, your ratings were saved.";

            return RedirectToAction("Details", "Matches", new { id = model.MatchId });
        }

        /// <summary>
        /// Redisplays the rating form with the submitted values after reloading its read-only
        /// display data.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidCreateViewAsync(RatingFormViewModel model)
        {
            if (model.MatchId == Guid.Empty)
            {
                var emptyIdError = ratingDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await ratingService.GetFormAsync(model.MatchId, GetUserId());

            if (!response.IsSuccess)
            {
                var errorViewModel = ratingDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            ratingDataBuilder.RatingFormApplyDisplayData(model, response.ResponseData);

            return View(nameof(Create), model);
        }
    }
}