using PlayOn.Services.Data;
using PlayOn.Web.ViewModels;
using PlayOn.Web.ViewModels.Error;
using System.Collections.Immutable;

namespace PlayOn.Web.DataBuilders
{
    /// <summary>
    /// Base class of the data builders, the classes that map between view models and the request
    /// and response models of the services. Provides the paging and error mapping shared by all of
    /// them.
    /// </summary>
    public abstract class DataBuilder
    {
        /// <summary>
        /// Maps the paging input of the query string to the paging request sent to a service.
        /// </summary>
        public virtual PageRequestData PageInputToPageRequestData(PageInputModel source)
        {
            var result = new PageRequestData
            {
                PageNumber = source.PageNumber,
                PageSize = source.PageSize,
            };
            return result;
        }

        /// <summary>Maps the paging information of a service result to its view model.</summary>
        public PageInfoViewModel PageInfoToViewModel(PageInfo source)
        {
            var target = new PageInfoViewModel
            {
                PageNumber = source.PageNumber,
                PageSize = source.PageSize,
                TotalItemsCount = source.TotalItemsCount,
                TotalPages = source.TotalPages,
            };

            return target;
        }


        /// <summary>
        /// Maps a page of service results to a page view model, converting every item with the
        /// given mapper.
        /// </summary>
        public PageResultViewModel<TPageItemTarget>
            PageResultToViewModel<TPageItemSource, TPageItemTarget>(
                PageResult<TPageItemSource> source, Func<TPageItemSource, TPageItemTarget> mapper)
        {
            var pageInfoViewModel = PageInfoToViewModel(source.PageInfo);

            var target = new PageResultViewModel<TPageItemTarget>
            {
                PageInfo = pageInfoViewModel,
                PageItems = source.PageItems.Select(mapper).ToImmutableList(),
            };

            return target;
        }

        /// <summary>
        /// Maps a failed <c>ServiceStatus</c> to the error view model (HTTP code, title and
        /// message) shown to the user. Throws <see cref="InvalidOperationException"/> for
        /// <c>Success</c>.
        /// </summary>
        public virtual ErrorViewModel ServiceStatusToErrorViewModel(ServiceStatus status) => status switch
        {
            ServiceStatus.Forbidden => new ErrorViewModel
            {
                Code = StatusCodes.Status403Forbidden,
                Title = "Access Denied",
                Message = "You shall not pass! Well, at least not without the right permissions."
            },

            ServiceStatus.NotFound => new ErrorViewModel
            {
                Code = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Message = "We looked under the couch cushions and behind the database, but this resource is nowhere to be found."
            },

            ServiceStatus.Conflict => new ErrorViewModel
            {
                Code = StatusCodes.Status409Conflict,
                Title = "Conflict",
                Message = "Looks like someone beat you to it, or two pieces of data are refusing to get along. Refresh and try again."
            },

            ServiceStatus.TimeLocked => new ErrorViewModel
            {
                Code = StatusCodes.Status423Locked,
                Title = "Time Locked",
                Message = "Hold your horses—this resource is locked in a time capsule right now. Come back when the clock says it's ready."
            },

            ServiceStatus.Success => throw new InvalidOperationException("Cannot map a Success status to an error view model."),

            _ => new ErrorViewModel
            {
                Code = StatusCodes.Status500InternalServerError,
                Title = "Unexpected Error",
                Message = "Something went sideways in a way we didn't even have a category for."
            }
        };
    }
}
