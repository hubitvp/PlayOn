using Microsoft.AspNetCore.Mvc;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.ViewModels;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.Areas.Admin.Controllers
{
    /// <summary>Administration of venue slots (venue, date and opening hours).</summary>
    public class VenuesController : AdminBaseController
    {
        private readonly IAdminVenueService venueService;
        private readonly AdminVenueDataBuilder venueDataBuilder;

        /// <summary>
        /// Initializes a new instance of the <see cref="VenuesController"/> class.
        /// </summary>
        public VenuesController(
            IAdminVenueService venueService,
            AdminVenueDataBuilder venueDataBuilder)
        {
            this.venueService = venueService;
            this.venueDataBuilder = venueDataBuilder;
        }

        /// <summary>Shows one page of venue slots that match the search filter.</summary>
        [HttpGet]
        public async Task<IActionResult>
            Index(
                [FromQuery] AdminVenueSearchInputModel input,
                [FromQuery] PageInputModel pageInputModel)
        {
            if (!ModelState.IsValid)
            {
                return await ReturnInvalidIndexViewAsync(input);
            }

            var requestData = venueDataBuilder.VenueQueryToRequestData(input);

            var pageRequestData = venueDataBuilder.PageInputToPageRequestData(pageInputModel);

            var response = await venueService.GetVenuesAsync(requestData, pageRequestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return await ReturnInvalidIndexViewAsync(input);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            return View(venueDataBuilder.VenueListToViewModel(response.ResponseData, input));
        }

        /// <summary>Shows the form for creating a venue slot.</summary>
        [HttpGet]
        public IActionResult Create()
        {
            return View(venueDataBuilder.NewVenueForm());
        }

        /// <summary>Creates a venue slot and redirects to the list.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AdminVenueFormViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var requestData = venueDataBuilder.VenueFormToCreateRequestData(model);

            var response = await venueService.CreateAsync(requestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return View(model);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "The venue slot was created.";

            return RedirectToAction(nameof(Index));
        }

        /// <summary>Shows the form for editing a venue slot.</summary>
        [HttpGet]
        public async Task<IActionResult> Edit(Guid id)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = venueDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await venueService.GetForEditAsync(id);

            if (!response.IsSuccess)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            return View(venueDataBuilder.VenueToFormViewModel(response.ResponseData));
        }

        /// <summary>Saves the changes to a venue slot and redirects to the list.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Guid id, AdminVenueFormViewModel model)
        {
            model.Id = id;

            if (id == Guid.Empty)
            {
                var emptyIdError = venueDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var requestData = venueDataBuilder.VenueFormToUpdateRequestData(id, model);

            var response = await venueService.UpdateAsync(requestData);

            if (response.Status == ServiceStatus.InvalidInput)
            {
                AddServiceErrors(response.Errors);
                return View(model);
            }

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = "The venue slot was updated.";

            return RedirectToAction(nameof(Index));
        }

        /// <summary>Marks a venue slot as deleted. A deleted slot can be restored later.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(Guid id)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = venueDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await venueService.DeleteAsync(id);

            return HandleToggle(response, "The venue slot was deleted.");
        }

        /// <summary>Restores a venue slot that was marked as deleted.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(Guid id)
        {
            if (id == Guid.Empty)
            {
                var emptyIdError = venueDataBuilder.ServiceStatusToErrorViewModel(ServiceStatus.NotFound);
                return View("Error", emptyIdError);
            }

            var response = await venueService.RestoreAsync(id);

            return HandleToggle(response, "The venue slot was restored.");
        }

        /// <summary>
        /// Rebuilds the venue list view after the search filter failed validation.
        /// </summary>
        private async Task<IActionResult>
            ReturnInvalidIndexViewAsync(
                AdminVenueSearchInputModel input)
        {
            var requestData = venueDataBuilder.VenueQueryToRequestData(input);

            var response = await venueService.GetVenuesAsync(requestData, new PageRequestData());

            if (response.Status != ServiceStatus.Success)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            var viewModel = venueDataBuilder.VenueListToViewModel(response.ResponseData, input);

            return View(nameof(Index), viewModel);
        }

        /// <summary>
        /// Shows the error page when the delete or restore failed, otherwise sets the success
        /// message and redirects to the list.
        /// </summary>
        private IActionResult HandleToggle(ServiceResponse<Guid> response, string successMessage)
        {
            if (!response.IsSuccess)
            {
                var errorViewModel = venueDataBuilder.ServiceStatusToErrorViewModel(response.Status);
                return View("Error", errorViewModel);
            }

            TempData["Success"] = successMessage;

            return RedirectToAction(nameof(Index));
        }
    }
}