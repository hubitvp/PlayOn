using PlayOn.Common.Extensions;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminVenues.RequestData;
using PlayOn.Services.Data.AdminVenues.ResponseModels;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.ViewModels.Admin;

namespace PlayOn.Web.DataBuilders;

/// <summary>
/// Maps between the venue administration view models and the venue administration service models.
/// </summary>
public class AdminVenueDataBuilder : AdminDataBuilder
{
    private readonly IDisplayFormatter displayFormatter;
    private readonly TimeProvider timeProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminVenueDataBuilder"/> class.
    /// </summary>
    public AdminVenueDataBuilder(
        IDisplayFormatter displayFormatter,
        TimeProvider timeProvider)
    {
        this.displayFormatter = displayFormatter;
        this.timeProvider = timeProvider;
    }

    /// <summary>Maps the venue search filter to the query request of the service.</summary>
    public AdminVenueQueryRequestData
        VenueQueryToRequestData(AdminVenueSearchInputModel input)
    {
        var result = new AdminVenueQueryRequestData
        {
            Search = input.Search,
            Status = input.Status
        };

        return result;
    }

    /// <summary>
    /// Maps a page of venue slots and the search filter to the venue list view model.
    /// </summary>
    public AdminVenueListViewModel
        VenueListToViewModel(
            PageResult<AdminVenueResponseModel> servicePage,
            AdminVenueSearchInputModel input)
    {

        var targetPage = PageResultToViewModel(servicePage, VenueToViewModel);

        var result = new AdminVenueListViewModel
        {
            Search = input.Search,
            Status = input.Status,
            Page = targetPage,
        };

        return result;
    }

    /// <summary>
    /// Maps a venue slot to a list row, with formatted date, start time and opening hours.
    /// </summary>
    public AdminVenueItemViewModel
        VenueToViewModel(AdminVenueResponseModel source)
    {
        var result = new AdminVenueItemViewModel
        {
            Id = source.Id,
            Name = source.Name,
            Address = source.Address,
            City = source.City,
            Date = displayFormatter.ShortDate(source.Date),
            StartsAt = displayFormatter.Time(source.StartsAt),
            OpeningHours = $"{displayFormatter.Time(source.OpensAt)} - {displayFormatter.Time(source.ClosesAt)}",
            IsDeleted = source.IsDeleted,
            IsBooked = source.IsBooked,
            MatchTitle = source.MatchTitle
        };

        return result;
    }

    /// <summary>
    /// Creates the form for a new venue slot, prefilled with tomorrow's date (by the application
    /// clock), opening hours of 08:00 to 22:00 and a start time of 18:00.
    /// </summary>
    public AdminVenueFormViewModel
        NewVenueForm()
    {
        var tomorrow = DateOnly.FromDateTime(timeProvider.GetLocalDateTime()).AddDays(1);

        var result = new AdminVenueFormViewModel
        {
            Date = tomorrow,
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(22, 0),
            StartsAt = new TimeOnly(18, 0)
        };

        return result;
    }

    /// <summary>Maps a venue slot to the edit form.</summary>
    public AdminVenueFormViewModel
        VenueToFormViewModel(AdminVenueEditResponseModel source)
    {
        var result = new AdminVenueFormViewModel
        {
            Id = source.Id,
            IsBooked = source.IsBooked,
            Name = source.Name,
            Address = source.Address,
            City = source.City,
            Latitude = source.Latitude,
            Longitude = source.Longitude,
            Date = source.Date,
            StartsAt = source.StartsAt,
            OpensAt = source.OpensAt,
            ClosesAt = source.ClosesAt
        };

        return result;
    }

    /// <summary>Maps the submitted venue form to the create request of the service.</summary>
    public AdminVenueCreateRequestData
        VenueFormToCreateRequestData(AdminVenueFormViewModel source)
    {
        var result = new AdminVenueCreateRequestData();

        CopyForm(source, result);

        return result;
    }

    /// <summary>Maps the submitted venue form to the update request of the service.</summary>
    public AdminVenueUpdateRequestData
        VenueFormToUpdateRequestData(Guid venueId, AdminVenueFormViewModel source)
    {
        var result = new AdminVenueUpdateRequestData
        {
            VenueId = venueId
        };

        CopyForm(source, result);

        return result;
    }

    /// <summary>Copies the fields of the venue form to a create or update request.</summary>
    private static void CopyForm(AdminVenueFormViewModel source, AdminVenueRequestDataBase target)
    {
        target.Name = source.Name;
        target.Address = source.Address;
        target.City = source.City;
        target.Latitude = source.Latitude;
        target.Longitude = source.Longitude;
        target.Date = source.Date;
        target.StartsAt = source.StartsAt;
        target.OpensAt = source.OpensAt;
        target.ClosesAt = source.ClosesAt;
    }
}
