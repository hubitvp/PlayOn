namespace PlayOn.Web.ViewModels.Admin
{
    /// <summary>
    /// View model of the administrator sports list: a page of sports and the applied search.
    /// </summary>
    public class AdminSportListViewModel
    {
        /// <summary>
        /// Sports on the current page.
        /// </summary>
        public required PageResultViewModel<AdminSportItemViewModel> Page { get; init; }

        /// <summary>
        /// Search term applied to the list, if any.
        /// </summary>
        public string? Search { get; init; }
    }
}
