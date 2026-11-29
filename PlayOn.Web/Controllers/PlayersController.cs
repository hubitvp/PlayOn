using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels.Players;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Player profiles: shows the profile of any player and lets signed-in players edit their own.
    /// </summary>
    public class PlayersController : BaseController
    {
        private readonly IPlayerService playerService;
        private readonly PlayerDataBuilder playerDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="PlayersController"/> class.
        /// </summary>
        public PlayersController(
            IPlayerService playerService,
            PlayerDataBuilder playerDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.playerService = playerService;
            this.playerDataBuilder = playerDataBuilder;
        }

        /// <summary>Shows the profile of the player with the given id.</summary>
        [HttpGet]
        public async Task<IActionResult> Details(Guid id)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = playerDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var userId = GetUserId();

            var response = await playerService.GetProfileAsync(userId, id);

            if (!response.IsSuccess)
            {
                var errorViewModel = playerDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = playerDataBuilder
                .PlayerProfileToViewModel(response.ResponseData);

            return View(viewModel);
        }

        /// <summary>Shows the form for editing the profile of the current user.</summary>
        [HttpGet]
        public async Task<IActionResult> Edit()
        {
            var userId = GetUserId();

            var serviceResponse = await playerService.GetForEditAsync(userId);

            if (!serviceResponse.IsSuccess)
            {
                var errorViewModel = playerDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = playerDataBuilder.PlayerEditToViewModel(serviceResponse.ResponseData);

            return View(viewModel);
        }

        /// <summary>
        /// Saves the profile of the current user and redirects to the profile page.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ProfileEditViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidEditViewAsync(model);
            }

            var requestData = playerDataBuilder
                .PlayerEditToRequestData(GetUserId(), model);

            var serviceResponse = await playerService.UpdateAsync(requestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidEditViewAsync(model);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = playerDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "Your profile was saved.";

            return RedirectToAction(nameof(Details), new { id = GetUserId() });
        }

        /// <summary>
        /// Redisplays the profile form with the submitted values after reloading its read-only
        /// display data.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidEditViewAsync(ProfileEditViewModel model)
        {
            var response = await playerService.GetForEditAsync(GetUserId());

            if (!response.IsSuccess)
            {
                var errorViewModel = playerDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            playerDataBuilder.PlayerEditApplyDisplayData(model, response.ResponseData);

            return View(nameof(Edit), model);
        }
    }
}