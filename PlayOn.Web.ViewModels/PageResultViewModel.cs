namespace PlayOn.Web.ViewModels
{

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
