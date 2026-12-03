using PlayOn.Services.Data.AdminVenues;
using PlayOn.Services.Data.AdminVenues.RequestData;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for AdminVenueDataBuilderTests.</summary>
[TestClass]
public class AdminVenueDataBuilderTests
{
    /// <summary>Verifies Venue Projection Free Slot Is Not Booked And Has No Match Title.</summary>
    [TestMethod]
    public void VenueProjection_FreeSlot_IsNotBookedAndHasNoMatchTitle()
    {
        var venue = ModelFactory.CreateVenue(3);

        var result = AdminVenueDataBuilder.VenueProjection().Compile()(venue);

        Assert.AreEqual(venue.Id, result.Id);
        Assert.AreEqual("Central Sports Park", result.Name);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleOpensAt, result.OpensAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.IsFalse(result.IsDeleted);
        Assert.IsFalse(result.IsBooked);
        Assert.IsNull(result.MatchTitle);
    }

    /// <summary>Verifies Venue Projection Booked Slot Is Booked And Shows The Match Title.</summary>
    [TestMethod]
    public void VenueProjection_BookedSlot_IsBookedAndShowsTheMatchTitle()
    {
        var match = ModelFactory.CreateMatch();

        var result = AdminVenueDataBuilder.VenueProjection().Compile()(match.Event!.Venue);

        Assert.IsTrue(result.IsBooked);
        Assert.AreEqual("Saturday Morning Football", result.MatchTitle);
    }

    /// <summary>Verifies Venue Projection Deleted Slot Keeps The Deleted Flag.</summary>
    [TestMethod]
    public void VenueProjection_DeletedSlot_KeepsTheDeletedFlag()
    {
        var venue = ModelFactory.CreateVenue();
        venue.IsDeleted = true;

        var result = AdminVenueDataBuilder.VenueProjection().Compile()(venue);

        Assert.IsTrue(result.IsDeleted);
    }

    /// <summary>Verifies Venue To Response Model Maps Every Field.</summary>
    [TestMethod]
    public void VenueToResponseModel_MapsEveryField()
    {
        var row = new AdminVenueRow
        {
            Id = ModelFactory.Id(4),
            Name = "Eastside Arena",
            Address = "12 East Boulevard",
            City = "Plovdiv",
            Date = ModelFactory.SampleDate,
            StartsAt = ModelFactory.SampleStart,
            OpensAt = ModelFactory.SampleOpensAt,
            ClosesAt = ModelFactory.SampleClosesAt,
            IsDeleted = true,
            IsBooked = true,
            MatchTitle = "Padel After Work"
        };

        var result = AdminVenueDataBuilder.VenueToResponseModel(row);

        Assert.AreEqual(row.Id, result.Id);
        Assert.AreEqual("Eastside Arena", result.Name);
        Assert.AreEqual("12 East Boulevard", result.Address);
        Assert.AreEqual("Plovdiv", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleOpensAt, result.OpensAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.IsTrue(result.IsDeleted);
        Assert.IsTrue(result.IsBooked);
        Assert.AreEqual("Padel After Work", result.MatchTitle);
    }

    /// <summary>Verifies Venue To Edit Response Model Uses The Given Booked Flag And Maps Coordinates.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void VenueToEditResponseModel_UsesTheGivenBookedFlagAndMapsCoordinates(bool isBooked)
    {
        var venue = ModelFactory.CreateVenue(6);

        var result = AdminVenueDataBuilder.VenueToEditResponseModel(venue, isBooked);

        Assert.AreEqual(isBooked, result.IsBooked);
        Assert.AreEqual(venue.Id, result.Id);
        Assert.AreEqual("Central Sports Park", result.Name);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(42.6977m, result.Latitude);
        Assert.AreEqual(23.3219m, result.Longitude);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleOpensAt, result.OpensAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.IsFalse(result.IsDeleted);
    }

    /// <summary>Verifies To Entity Maps Fields And Trims Text Values.</summary>
    [TestMethod]
    public void ToEntity_MapsFieldsAndTrimsTextValues()
    {
        var request = new AdminVenueCreateRequestData
        {
            Name = "  Riverside Fields ",
            Address = " 9 River Lane  ",
            City = "  Ruse ",
            Latitude = 43.8m,
            Longitude = 25.95m,
            Date = ModelFactory.SampleDate,
            StartsAt = new TimeOnly(18, 30),
            OpensAt = new TimeOnly(8, 0),
            ClosesAt = new TimeOnly(21, 0)
        };

        var result = AdminVenueDataBuilder.ToEntity(request);

        Assert.AreEqual("Riverside Fields", result.Name);
        Assert.AreEqual("9 River Lane", result.Address);
        Assert.AreEqual("Ruse", result.City);
        Assert.AreEqual(43.8m, result.Latitude);
        Assert.AreEqual(25.95m, result.Longitude);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(new TimeOnly(18, 30), result.StartsAt);
        Assert.AreEqual(new TimeOnly(8, 0), result.OpensAt);
        Assert.AreEqual(new TimeOnly(21, 0), result.ClosesAt);
        Assert.AreNotEqual(Guid.Empty, result.Id);
    }

    /// <summary>Verifies Apply To Entity Overwrites Fields But Keeps Id And Deleted Flag.</summary>
    [TestMethod]
    public void ApplyToEntity_OverwritesFieldsButKeepsIdAndDeletedFlag()
    {
        var target = ModelFactory.CreateVenue(8, "Old", "Old address", "Old city");
        target.IsDeleted = true;
        var request = new AdminVenueUpdateRequestData
        {
            VenueId = target.Id,
            Name = " New name ",
            Address = " New address ",
            City = " Varna ",
            Latitude = 43.2m,
            Longitude = 27.9m,
            Date = new DateOnly(2026, 12, 1),
            StartsAt = new TimeOnly(20, 0),
            OpensAt = new TimeOnly(9, 0),
            ClosesAt = new TimeOnly(23, 0)
        };

        AdminVenueDataBuilder.ApplyToEntity(request, target);

        Assert.AreEqual(ModelFactory.Id(8), target.Id);
        Assert.IsTrue(target.IsDeleted);
        Assert.AreEqual("New name", target.Name);
        Assert.AreEqual("New address", target.Address);
        Assert.AreEqual("Varna", target.City);
        Assert.AreEqual(43.2m, target.Latitude);
        Assert.AreEqual(27.9m, target.Longitude);
        Assert.AreEqual(new DateOnly(2026, 12, 1), target.Date);
        Assert.AreEqual(new TimeOnly(20, 0), target.StartsAt);
        Assert.AreEqual(new TimeOnly(9, 0), target.OpensAt);
        Assert.AreEqual(new TimeOnly(23, 0), target.ClosesAt);
    }
}
