namespace PlayOn.Web.ViewModels
{
    ///// <summary>
    ///// Base view model holding the paging information of a list.
    ///// </summary>
    //public class PageViewModel
    //{
    //    /// <summary>
    //    /// Number of the current page.
    //    /// </summary>
    //    public int Page { get; set; } = FirstPage;


    //    /// <summary>
    //    /// Number of items per page.
    //    /// </summary>
    //    public int PageSize { get; set; } = DefaultPageSize;
    //    /// <summary>
    //    /// Total number of pages.
    //    /// </summary>
    //    public int TotalPages { get; set; } = 0;


    //    /// <summary>
    //    /// Function that builds the URL of the given page number.
    //    /// </summary>
    //    public required Func<int, string> PageUrl { get; init; }
    //}


    /// <summary>
    /// Base view model holding the paging information of a list.
    /// </summary>
    //public class PageViewModel<TData>
    //{
    //    /// <summary>
    //    /// Number of the current page.
    //    /// </summary>
    //    public int PageNumber { get; set; } = FirstPage;


    //    public IReadOnlyList<TData> PageItems { get; set; } = Array.Empty<TData>();


    //    /// <summary>
    //    /// Number of items per page.
    //    /// </summary>
    //    public int PageSize { get; set; } = DefaultPageSize;
    //    /// <summary>
    //    /// Total number of pages.
    //    /// </summary>
    //    public int TotalPages { get; set; } = 0;


    //    public int TotalItemsCount { get; set; } = 0;


    //    /// <summary>
    //    /// Function that builds the URL of the given page number.
    //    /// </summary>
    //    public required Func<int, string> PageUrl { get; init; }
    //}

    public class PageResultViewModel<TPageItem>
    {
        public IReadOnlyList<TPageItem> PageItems { get; set; } = [];

        public PageInfoViewModel PageInfo { get; set; } = null!;

        public static PageResultViewModel<TPageItem> EmptyPage()
        {
            return new PageResultViewModel<TPageItem>
            {
                PageInfo = new PageInfoViewModel()
            };
        }
    }




}
