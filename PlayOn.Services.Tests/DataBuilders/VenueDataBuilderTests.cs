using PlayOn.Common.Enums;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for VenueDataBuilderTests.</summary>
[TestClass]
public class VenueDataBuilderTests
{
    /// <summary>Verifies Venue Projection Maps Venue Court And Match Fields.</summary>
    [TestMethod]
    public void VenueProjection_MapsVenueCourtAndMatchFields()
    {
        var match = ModelFactory.CreateMatch(3);
        var venue = match.Event!.Venue;

        var result = VenueDataBuilder.VenueProjection().Compile()(venue);

        Assert.AreEqual(venue.Id, result.Id);
        Assert.AreEqual("Central Sports Park", result.Name);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(ModelFactory.SampleOpensAt, result.OpensAt);
        Assert.AreEqual(ModelFactory.SampleClosesAt, result.ClosesAt);
        Assert.AreEqual(match.Id, result.MatchId);
        Assert.AreEqual("Saturday Morning Football", result.MatchTitle);
        Assert.AreEqual("Main Football Pitch", result.Court.Name);
        Assert.AreEqual(SportIcon.Football, result.Court.SportIcon);
        Assert.AreEqual(Surface.Artificial, result.Court.Surface);
        Assert.AreEqual(22, result.Court.Capacity);
        Assert.AreEqual(80m, result.Court.HourlyPrice);
    }

    /// <summary>Verifies Venue To Response Model Gives The Same Result As The Projection.</summary>
    [TestMethod]
    public void VenueToResponseModel_GivesTheSameResultAsTheProjection()
    {
        var match = ModelFactory.CreateMatch(3);
        var venue = match.Event!.Venue;

        var projected = VenueDataBuilder.VenueProjection().Compile()(venue);
        var mapped = VenueDataBuilder.VenueToResponseModel(venue);

        Assert.AreEqual(projected.Id, mapped.Id);
        Assert.AreEqual(projected.Name, mapped.Name);
        Assert.AreEqual(projected.Address, mapped.Address);
        Assert.AreEqual(projected.City, mapped.City);
        Assert.AreEqual(projected.Date, mapped.Date);
        Assert.AreEqual(projected.StartsAt, mapped.StartsAt);
        Assert.AreEqual(projected.OpensAt, mapped.OpensAt);
        Assert.AreEqual(projected.ClosesAt, mapped.ClosesAt);
        Assert.AreEqual(projected.MatchId, mapped.MatchId);
        Assert.AreEqual(projected.MatchTitle, mapped.MatchTitle);
        Assert.AreEqual(projected.Court.Name, mapped.Court.Name);
        Assert.AreEqual(projected.Court.SportIcon, mapped.Court.SportIcon);
        Assert.AreEqual(projected.Court.Surface, mapped.Court.Surface);
        Assert.AreEqual(projected.Court.Capacity, mapped.Court.Capacity);
        Assert.AreEqual(projected.Court.HourlyPrice, mapped.Court.HourlyPrice);
    }

    /// <summary>Verifies Court To Response Model Maps Court And Sport Icon.</summary>
    [TestMethod]
    public void CourtToResponseModel_MapsCourtAndSportIcon()
    {
        var matchEvent = ModelFactory.CreateMatch().Event!;
        matchEvent.Court = ModelFactory.CreateCourt(2, "Padel Court 1", Surface.Concrete, 4, 30m);
        matchEvent.Sport = ModelFactory.CreateSport(2, "Padel", SportIcon.TableTennisPaddle);

        var result = VenueDataBuilder.CourtToResponseModel(matchEvent);

        Assert.AreEqual("Padel Court 1", result.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, result.SportIcon);
        Assert.AreEqual(Surface.Concrete, result.Surface);
        Assert.AreEqual(4, result.Capacity);
        Assert.AreEqual(30m, result.HourlyPrice);
    }
}
