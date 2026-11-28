using PlayOn.Services.Data;
using PlayOn.Web.ViewModels;
using static PlayOn.Common.ApplicationConstants.PaginationConstants;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Base class for the administration data builders. Administration lists use their own
/// (larger) page size instead of the default one used on the public pages.
/// </summary>
public abstract class AdminDataBuilder : DataBuilder
{
    /// <inheritdoc />
    public override PageRequestData PageInputToPageRequestData(PageInputModel source)
    {
        var result = base.PageInputToPageRequestData(source);

        result.PageSize = AdminPageSize;

        return result;
    }
}
