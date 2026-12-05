using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using PlayOn.Common.Enums;
using PlayOn.Services.Data;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Extensions;
using PlayOn.Web.Tests.Helpers;
using PlayOn.Web.ViewModels;
using PlayOn.Common.Helpers;
using PlayOn.Services.Data.Venue.ResponseModels;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class VenueDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private VenueDataBuilder CreateBuilder() => new(formatter.Object);

    [TestMethod]
    public void CourtToViewModel_MapsEveryField()
    {
        var result = CreateBuilder().CourtToViewModel(Samples.VenueCourt());

        Assert.AreEqual("Main Football Pitch", result.Name);
        Assert.AreEqual(SportIcon.Football.ToCssClass(), result.SportIconCss);
        Assert.AreEqual("Artificial", result.Surface);
        Assert.AreEqual(22, result.Capacity);
        Assert.AreEqual("P[80]", result.HourlyPrice);
        formatter.Verify(f => f.Price(80m), Times.Once);
    }

    [TestMethod]
    public void VenueToViewModel_MapsTheTextFieldsAndMatch()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.Venue(4));

        Assert.AreEqual(Samples.Id(4), result.Id);
        Assert.AreEqual("Central Sports Park", result.Name);
        Assert.AreEqual("1 Main Street", result.Address);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(Samples.Id(77), result.MatchId);
        Assert.AreEqual("Saturday Morning Football", result.MatchTitle);
    }

    [TestMethod]
    public void VenueToViewModel_FormatsTheDateAndAllThreeTimes()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.Venue());

        Assert.AreEqual("D[2026-11-07]", result.Date);
        Assert.AreEqual("T[10:00]", result.StartsAt);
        Assert.AreEqual("T[07:00]", result.OpensAt);
        Assert.AreEqual("T[23:00]", result.ClosesAt);
    }

    [TestMethod]
    public void VenueToViewModel_SlugIsBuiltFromTheMatchTitle()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.Venue(matchTitle: "Late Night Padel!"));

        Assert.AreEqual(Slug.Create("Late Night Padel!"), result.Slug);
    }

    [TestMethod]
    public void VenueToViewModel_MapsTheCourt()
    {
        var result = CreateBuilder().VenueToViewModel(Samples.Venue());

        Assert.IsNotNull(result.Court);
        Assert.AreEqual("Main Football Pitch", result.Court.Name);
        Assert.AreEqual("P[80]", result.Court.HourlyPrice);
    }

    [TestMethod]
    public void VenueListToViewModel_MapsEveryVenueOfThePage()
    {
        var page = Samples.PageOf(Samples.Venue(1), Samples.Venue(2));

        var result = CreateBuilder().VenueListToViewModel(page, 1);

        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2) },
            result.Page.PageItems.Select(x => x.Id).ToArray());
        Assert.AreEqual(2, result.Page.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public void VenueListToViewModel_EmptyPage_GivesNoItems()
    {
        var result = CreateBuilder().VenueListToViewModel(Samples.PageOf<VenueResponseModel>(), 1);

        Assert.AreEqual(0, result.Page.PageItems.Count);
    }

    [TestMethod]
    public void VenueListToViewModel_TheRequestedPageArgumentDoesNotChangeThePageInfo()
    {
        var page = Samples.PageOf(Samples.Venue());

        var first = CreateBuilder().VenueListToViewModel(page, 1);
        var other = CreateBuilder().VenueListToViewModel(page, 9);

        Assert.AreEqual(first.Page.PageInfo.PageNumber, other.Page.PageInfo.PageNumber);
    }
}
