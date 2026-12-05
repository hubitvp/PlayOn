using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Web.ViewModels.Admin;
namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class AdminVenueDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private static readonly DateTimeOffset NowUtc = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);

    private AdminVenueDataBuilder CreateBuilder(TimeProvider? timeProvider = null)
    {
        return new AdminVenueDataBuilder(formatter.Object, timeProvider ?? new FixedTimeProvider(NowUtc));
    }

    [TestMethod]
    public void PageInputToPageRequestData_UsesTheAdminPageSize()
    {
        var result = CreateBuilder().PageInputToPageRequestData(new PageInputModel { PageNumber = 5, PageSize = 1 });

        Assert.AreEqual(5, result.PageNumber);
        Assert.AreEqual(PaginationConstants.AdminPageSize, result.PageSize);
    }

    [TestMethod]
    [DataRow("sofia", VenueStatusFilter.Free)]
    [DataRow(null, VenueStatusFilter.All)]
    [DataRow("park", VenueStatusFilter.Deleted)]
    public void VenueQueryToRequestData_CopiesTheSearchAndTheStatus(string? search, VenueStatusFilter status)
    {
        var result = CreateBuilder().VenueQueryToRequestData(
            new AdminVenueSearchInputModel { Search = search, Status = status });

        Assert.AreEqual(search, result.Search);
        Assert.AreEqual(status, result.Status);
    }

    [TestMethod]
    public void VenueListToViewModel_CopiesSearchAndStatusAndMapsThePage()
    {
        var servicePage = Samples.PageOf(Samples.AdminVenue(1), Samples.AdminVenue(2));
        var input = new AdminVenueSearchInputModel { Search = "park", Status = VenueStatusFilter.Booked };

        var result = CreateBuilder().VenueListToViewModel(servicePage, input);

        Assert.AreEqual("park", result.Search);
        Assert.AreEqual(VenueStatusFilter.Booked, result.Status);
        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2) },
            result.Page.PageItems.Select(x => x.Id).ToArray());
    }

    [TestMethod]
    public void VenueToViewModel_MapsTextAndFlagFields()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.AdminVenue(3));

        Assert.AreEqual(Samples.Id(3), result.Id);
        Assert.AreEqual("Central Sports Park", result.Name);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.IsTrue(result.IsDeleted);
        Assert.IsTrue(result.IsBooked);
        Assert.AreEqual("Saturday Morning Football", result.MatchTitle);
    }

    [TestMethod]
    public void VenueToViewModel_FormatsTheDateTheStartAndTheOpeningHours()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.AdminVenue());

        Assert.AreEqual("SD[2026-11-07]", result.Date);
        Assert.AreEqual("T[10:00]", result.StartsAt);
        Assert.AreEqual("T[07:00] - T[23:00]", result.OpeningHours);
        formatter.Verify(f => f.ShortDate(Samples.Date), Times.Once);
        formatter.Verify(f => f.Time(Samples.Start), Times.Once);
        formatter.Verify(f => f.Time(Samples.OpensAt), Times.Once);
        formatter.Verify(f => f.Time(Samples.ClosesAt), Times.Once);
    }

    [TestMethod]
    public void VenueToViewModel_FreeSlot_HasNoMatchTitle()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.AdminVenue(matchTitle: null));

        Assert.IsNull(result.MatchTitle);
    }

    // ---- NewVenueForm

    [TestMethod]
    public void NewVenueForm_StartsTomorrowWithTheDefaultTimes()
    {
        var result = CreateBuilder().NewVenueForm();

        Assert.AreEqual(new DateOnly(2026, 11, 8), result.Date);
        Assert.AreEqual(new TimeOnly(18, 0), result.StartsAt);
        Assert.AreEqual(new TimeOnly(8, 0), result.OpensAt);
        Assert.AreEqual(new TimeOnly(22, 0), result.ClosesAt);
    }

    [TestMethod]
    public void NewVenueForm_IsANewUnbookedSlotWithoutAnId()
    {
        var result = CreateBuilder().NewVenueForm();

        Assert.IsNull(result.Id);
        Assert.IsFalse(result.IsBooked);
    }

    [TestMethod]
    public void NewVenueForm_NearMidnight_RollsOverToTheNextMonthAndYear()
    {
        var provider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 31, 12, 0, 0, TimeSpan.Zero));

        var result = CreateBuilder(provider).NewVenueForm();

        Assert.AreEqual(new DateOnly(2027, 1, 1), result.Date);
    }

    [TestMethod]
    public void NewVenueForm_UsesTheMachineLocalDateTime()
    {
        var plusFourteen = TimeZoneInfo.CreateCustomTimeZone("Test+14", TimeSpan.FromHours(14), "Test+14", "Test+14");
        var provider = new FixedTimeProvider(new DateTimeOffset(2026, 11, 30, 10, 30, 0, TimeSpan.Zero), plusFourteen);
        var expected = DateOnly.FromDateTime(provider.GetLocalNow().LocalDateTime).AddDays(1);

        var result = CreateBuilder(provider).NewVenueForm();

        Assert.AreEqual(expected, result.Date);
    }

    // ---- Edit and request data

    [TestMethod]
    public void VenueToFormViewModel_MapsEveryEditableFieldAndTheBookedFlag()
    {
        var source = Samples.AdminVenueEdit(8);

        var result = CreateBuilder().VenueToFormViewModel(source);

        Assert.AreEqual(Samples.Id(8), result.Id);
        Assert.IsTrue(result.IsBooked);
        Assert.AreEqual("Central Sports Park", result.Name);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(42.6977m, result.Latitude);
        Assert.AreEqual(23.3219m, result.Longitude);
        Assert.AreEqual(Samples.Date, result.Date);
        Assert.AreEqual(Samples.Start, result.StartsAt);
        Assert.AreEqual(Samples.OpensAt, result.OpensAt);
        Assert.AreEqual(Samples.ClosesAt, result.ClosesAt);
    }

    private static AdminVenueFormViewModel CreateForm()
    {
        return new AdminVenueFormViewModel
        {
            Id = Samples.Id(77),
            IsBooked = true,
            Name = "Riverside Fields",
            Address = "9 River Lane",
            City = "Ruse",
            Latitude = 43.8m,
            Longitude = 25.95m,
            Date = new DateOnly(2026, 12, 1),
            StartsAt = new TimeOnly(18, 30),
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(21, 0)
        };
    }

    [TestMethod]
    public void VenueFormToCreateRequestData_CopiesEveryFormField()
    {
        var result = CreateBuilder().VenueFormToCreateRequestData(CreateForm());

        Assert.AreEqual("Riverside Fields", result.Name);
        Assert.AreEqual("9 River Lane", result.Address);
        Assert.AreEqual("Ruse", result.City);
        Assert.AreEqual(43.8m, result.Latitude);
        Assert.AreEqual(25.95m, result.Longitude);
        Assert.AreEqual(new DateOnly(2026, 12, 1), result.Date);
        Assert.AreEqual(new TimeOnly(18, 30), result.StartsAt);
        Assert.AreEqual(new TimeOnly(8, 0), result.OpensAt);
        Assert.AreEqual(new TimeOnly(21, 0), result.ClosesAt);
    }

    [TestMethod]
    public void VenueFormToUpdateRequestData_UsesTheVenueIdArgumentAndCopiesEveryFormField()
    {
        var result = CreateBuilder().VenueFormToUpdateRequestData(Samples.Id(5), CreateForm());

        Assert.AreEqual(Samples.Id(5), result.VenueId);
        Assert.AreEqual("Riverside Fields", result.Name);
        Assert.AreEqual("9 River Lane", result.Address);
        Assert.AreEqual("Ruse", result.City);
        Assert.AreEqual(43.8m, result.Latitude);
        Assert.AreEqual(25.95m, result.Longitude);
        Assert.AreEqual(new DateOnly(2026, 12, 1), result.Date);
        Assert.AreEqual(new TimeOnly(18, 30), result.StartsAt);
        Assert.AreEqual(new TimeOnly(8, 0), result.OpensAt);
        Assert.AreEqual(new TimeOnly(21, 0), result.ClosesAt);
    }
}
