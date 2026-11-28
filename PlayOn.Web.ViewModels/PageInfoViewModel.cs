namespace PlayOn.Web.ViewModels
{
    public class PageInfoViewModel
    {

        public int PageNumber { get; set; } = 1;

        public int PageSize { get; set; } = 6;

        public int TotalItemsCount { get; set; } = 0;

        public int TotalPages { get; set; } = 0;
    }
}
