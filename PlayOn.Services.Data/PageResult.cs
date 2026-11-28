
//using PlayOn.Common.ApplicationConstants;

namespace PlayOn.Services.Data
{
    /// <summary>
    /// Represents a paginated result.
    /// </summary>
    public class PageResult<TPageItem>
    {
        public PageResult(
            IReadOnlyList<TPageItem> pageItems,
            PageInfo pageInfo)
        {
            ArgumentNullException.ThrowIfNull(pageItems);
            ArgumentNullException.ThrowIfNull(pageInfo);

            if (pageItems.Count > pageInfo.PageSize)
            {
                throw new ArgumentException(
                    $"The number of page items cannot exceed the page size ({pageInfo.PageSize}).",
                    nameof(pageItems));
            }

            PageItems = pageItems;
            PageInfo = pageInfo;
        }

        public IReadOnlyList<TPageItem> PageItems { get; }

        public PageInfo PageInfo { get; }


        public static PageResult<TPageItem> EmptyPage()
        {
            return new PageResult<TPageItem>([], new PageInfo());
        }
    }
}
