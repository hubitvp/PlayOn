using PlayOn.Common.Helpers;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Venue.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.ViewModels.Venue;

namespace PlayOn.Web.DataBuilders;

/// <summary>Maps between the public venue list view models and the venue service models.</summary>
public class VenueDataBuilder : DataBuilder
{
    private readonly IDisplayFormatter displayFormatter;

    /// <summary>Initializes a new instance of the <see cref="VenueDataBuilder"/> class.</summary>
    public VenueDataBuilder(IDisplayFormatter displayFormatter)
    {
        this.displayFormatter = displayFormatter;
    }



    /// <summary>Maps a page of venues to the venue list view model.</summary>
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

    /// <summary>Maps a venue slot to its view model, with formatted date and times.</summary>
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

    /// <summary>
    /// Maps a court of a venue to its view model, with its sport icon and formatted hourly price.
    /// </summary>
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
