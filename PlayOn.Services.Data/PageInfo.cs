namespace PlayOn.Services.Data
{
    /// <summary>
    /// Contains normalized pagination information.
    /// </summary>
    public class PageInfo
    {
        private const int MinimumPageNumber = 1;
        private const int MinimumPageSize = 1;
        private const int MaximumPageSize = 50;

        public PageInfo()
        {

        }

        public PageInfo(
            int requestedPageNumber,
            int requestedPageSize,
            int totalItemsCount)
        {
            TotalItemsCount = Math.Max(0, totalItemsCount);

            PageSize = Math.Clamp(
                requestedPageSize,
                MinimumPageSize,
                MaximumPageSize);

            TotalPages = Math.Max(
                MinimumPageNumber,
                (int)Math.Ceiling(TotalItemsCount / (double)PageSize));

            PageNumber = Math.Clamp(
                requestedPageNumber,
                MinimumPageNumber,
                TotalPages);
        }

        public int PageNumber { get; private set; } = 1;

        public int PageSize { get; private set; } = 0;

        public int TotalItemsCount { get; private set; } = 0;

        public int TotalPages { get; private set; } = 1;
    }
}
