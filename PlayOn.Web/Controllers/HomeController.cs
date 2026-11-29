using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;
using PlayOn.Web.ViewModels.Home;

namespace PlayOn.Web.Controllers
{
    /// <summary>
    /// Serves the home page, which lists matches filtered by sport, city and start date.
    /// </summary>
    public class HomeController : BaseController
    {
        private readonly IHomeService homeService;
        private readonly HomeDataBuilder homeDataBuilder;

        /// <summary>Initializes a new instance of the <see cref="HomeController"/> class.</summary>
        public HomeController(
            IHomeService homeService,
            HomeDataBuilder homeDataBuilder,
            UserManager<ApplicationUser> userManager)
            : base(userManager)
        {
            this.homeService = homeService;
            this.homeDataBuilder = homeDataBuilder;
        }

        /// <summary>
        /// Shows the home page with the matches that fit the search filter. Redisplays the form
        /// with errors when the input is invalid and shows the error page for other service
        /// failures.
        /// </summary>
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult>
            Index(
                [FromQuery] HomeViewModel model,
                [FromQuery] PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidIndexViewAsync(model);
            }

            var searchRequestData = homeDataBuilder.HomeSearchToRequestData(model);

            var pageRequestData = homeDataBuilder.PageInputToPageRequestData(pageInputModel);

            var serviceResponse = await homeService
                .GetMainResponseModelAsync(searchRequestData, pageRequestData);

            if (serviceResponse.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(serviceResponse.Errors);
                return await ReturnInvalidIndexViewAsync(model);
            }

            if (serviceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = homeDataBuilder.ServiceStatusToErrorViewModel(serviceResponse.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = homeDataBuilder
                .HomeToViewModel(model, serviceResponse.ResponseData);

            return View(viewModel);
        }

        /// <summary>Shows the privacy policy page.</summary>
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Privacy()
        {
            return View();
        }

        /// <summary>
        /// Redisplays the home page with the submitted filter and the sport options, without
        /// results.
        /// </summary>
        private async Task<IActionResult> ReturnInvalidIndexViewAsync(HomeViewModel model)
        {
            var sportOptionsServiceResponse = await homeService.GetSportOptionsAsync();

            if (sportOptionsServiceResponse.Status != ServiceStatus.Success)
            {
                var errorViewModel = homeDataBuilder.ServiceStatusToErrorViewModel(sportOptionsServiceResponse.Status);
                return View("Error", errorViewModel);
            }

            model.SportOptions = sportOptionsServiceResponse.ResponseData
                .Select(x => homeDataBuilder.HomeSportOptionsToSelectListItem(x, model.SportId));

            return View(model);
        }
    }
}