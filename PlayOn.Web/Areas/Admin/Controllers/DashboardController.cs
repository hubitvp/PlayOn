using Microsoft.AspNetCore.Mvc;
using PlayOn.Services.Contracts;
using PlayOn.Web.DataBuilders;

namespace PlayOn.Web.Areas.Admin.Controllers
{
    /// <summary>Administration dashboard with site statistics and the upcoming matches.</summary>
    public class DashboardController : AdminBaseController
    {
        private readonly IAdminDashboardService dashboardService;
        private readonly AdminDashboardDataBuilder dashboardDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="DashboardController"/> class.
        /// </summary>
        public DashboardController(
            IAdminDashboardService dashboardService,
            AdminDashboardDataBuilder dashboardDataBuilder)
        {
            this.dashboardService = dashboardService;
            this.dashboardDataBuilder = dashboardDataBuilder;
        }

        /// <summary>Shows the dashboard.</summary>
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var response = await dashboardService.GetDashboardAsync();

            if (!response.IsSuccess)
            {
                var errorViewModel = dashboardDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = dashboardDataBuilder.DashboardToViewModel(response.ResponseData);

            return View(viewModel);
        }
    }
}