using Microsoft.AspNetCore.Mvc;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.Areas.Admin.Controllers
{
    /// <summary>Administration of the sports the site offers.</summary>
    public class SportsController : AdminBaseController
    {
        private readonly IAdminSportService sportService;
        private readonly AdminSportDataBuilder sportDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="SportsController"/> class.
        /// </summary>
        public SportsController(
            IAdminSportService sportService,
            AdminSportDataBuilder sportDataBuilder)
        {
            this.sportService = sportService;
            this.sportDataBuilder = sportDataBuilder;
        }

        /// <summary>Shows one page of sports that match the search filter.</summary>
        [HttpGet]
        public async Task<IActionResult>
            Index(
                [FromQuery] AdminSportSearchInputModel input,
                PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidIndexViewAsync(input);
            }

            var requestData = sportDataBuilder.SportQueryToRequestData(input);

            var pageRequestData = sportDataBuilder.PageInputToPageRequestData(pageInputModel);

            var response = await sportService.GetSportsAsync(requestData, pageRequestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return await ReturnInvalidIndexViewAsync(input);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = sportDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = sportDataBuilder.SportListToViewModel(response.ResponseData, input);

            return View(viewModel);
        }

        /// <summary>Shows the form for creating a sport.</summary>
        [HttpGet]
        public IActionResult Create()
        {
            return View(new AdminSportFormViewModel());
        }

        /// <summary>Creates a sport and redirects to the list.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdminSportFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var requestData = sportDataBuilder.SportFormToCreateRequestData(model);

            var response = await sportService.CreateAsync(requestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return View(model);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = sportDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "The sport was created.";

            return RedirectToAction(nameof(Index));
        }

        /// <summary>Shows the form for editing a sport.</summary>
        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = sportDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await sportService.GetForEditAsync(id);

            if (!response.IsSuccess)
            {
                var errorViewModel = sportDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = sportDataBuilder.SportToFormViewModel(response.ResponseData);

            return View(viewModel);
        }

        /// <summary>Saves the changes to a sport and redirects to the list.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, AdminSportFormViewModel model)
        {
            model.Id = id;

            if (id == Guid.Empty)
            {
                var emptyIdError = sportDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var requestData = sportDataBuilder.SportFormToUpdateRequestData(id, model);

            var response = await sportService.UpdateAsync(requestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return View(model);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = sportDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "The sport was updated.";

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Deletes a sport. The list only offers deletion for sports that are not in use.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = sportDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await sportService.DeleteAsync(id);

            if (!response.IsSuccess)
            {
                var errorViewModel = sportDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "The sport was deleted.";

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Rebuilds the sport list view after the search filter failed validation.
        /// </summary>
        private async Task<IActionResult>
            ReturnInvalidIndexViewAsync(
                AdminSportSearchInputModel input)
        {
            var requestData = sportDataBuilder.SportQueryToRequestData(input);

            var response = await sportService.GetSportsAsync(requestData, new PageRequestData());

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = sportDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = sportDataBuilder.SportListToViewModel(response.ResponseData, input);

            return View(nameof(Index), viewModel);
        }
    }
}