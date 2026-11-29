using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;

namespace PlayOn.Web.Controllers
{
    /// <summary>Public, paged list of the available venue slots.</summary>
    [AllowAnonymous]
    public class VenuesController : BaseController
    {
        private readonly IVenueService venueService;
        private readonly VenueDataBuilder venueDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="VenuesController"/> class.
        /// </summary>
        public VenuesController(
            IVenueService venueService,
            VenueDataBuilder venueDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.venueService = venueService;
            this.venueDataBuilder = venueDataBuilder;
        }

        /// <summary>Shows one page of venues.</summary>
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult>
            Index([FromQuery] PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidIndexViewAsync(pageInputModel);
            }

            var requestData = venueDataBuilder.PageInputToPageRequestData(pageInputModel);

            var response = await venueService.GetSinglePageAsync(requestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return await ReturnInvalidIndexViewAsync(pageInputModel);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = venueDataBuilder
                .VenueListToViewModel(response.ResponseData, requestData.PageNumber);

            return View(viewModel);
        }

        /// <summary>
        /// Rebuilds the venue list view after the paging input failed validation.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidIndexViewAsync(PageInputModel pageInputModel)
        {
            var requestData = venueDataBuilder.PageInputToPageRequestData(pageInputModel);

            var response = await venueService.GetSinglePageAsync(requestData);

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = venueDataBuilder
                .VenueListToViewModel(response.ResponseData, requestData.PageNumber);

            return View(nameof(Index), viewModel);
        }
    }
}