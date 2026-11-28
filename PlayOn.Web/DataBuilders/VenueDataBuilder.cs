using PlayOn.Common.Helpers;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Venue.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Venue;

namespace PlayOn.Web.DataBuilders;

public class VenueDataBuilder : DataBuilder
{
    private readonly IDisplayFormatter displayFormatter;

    public VenueDataBuilder(IDisplayFormatter displayFormatter)
    {
        this.displayFormatter = displayFormatter;
    }

    //public VenueQueryRequestData
    //    VenueQueryToRequestData(int page)
    //{
    //    var result = new VenueQueryRequestData
    //    {
    //        Page = page,
    //        PageSize = DefaultPageSize
    //    };

    //    return result;
    //}

    public VenueViewModel
        VenueListToViewModel(
            PageResult<VenueResponseModel> servicePage,
            int requestedPage)
    {

        var targetPage = PageResultToViewModel(servicePage, VenueToViewModel);

        var result = new VenueViewModel
        {
            Page = targetPage,
        };

        return result;
    }

    public VenueViewModelData
        VenueToViewModel(VenueResponseModel source)
    {
        var result = new VenueViewModelData
        {
            Id = source.Id,
            Name = source.Name,
            Address = source.Address,
            City = source.City,
            Date = displayFormatter.Date(source.Date),
            StartsAt = displayFormatter.Time(source.StartsAt),
            OpensAt = displayFormatter.Time(source.OpensAt),
            ClosesAt = displayFormatter.Time(source.ClosesAt),
            MatchId = source.MatchId,
            MatchTitle = source.MatchTitle,
            Slug = Slug.Create(source.MatchTitle),
            Court = CourtToViewModel(source.Court)
        };

        return result;
    }

    public VenueCourtViewModel
        CourtToViewModel(VenueCourtResponseModel source)
    {
        var result = new VenueCourtViewModel
        {
            Name = source.Name,
            SportIconCss = source.SportIcon.ToCssClass(),
            Surface = source.Surface.ToString(),
            Capacity = source.Capacity,
            HourlyPrice = displayFormatter.Price(source.HourlyPrice)
        };

        return result;
    }
}
