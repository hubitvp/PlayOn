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
using PlayOn.Services.Data.Home.ResponseModels;
using PlayOn.Web.ViewModels.Home;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class HomeDataBuilderTests
{
    private readonly Mock<IDisplayFormatter> formatter = FormatterMock.Create();

    private HomeDataBuilder CreateBuilder() => new(formatter.Object);

    // ---- HomeSportOptionsToSelectListItem

    [TestMethod]
    public void HomeSportOptionsToSelectListItem_MapsNameAndIdToTextAndValue()
    {
        var source = new HomeSportOptionsResponseModel { Id = Samples.Id(4), Name = "Padel" };

        var result = CreateBuilder().HomeSportOptionsToSelectListItem(source, null);

        Assert.AreEqual("Padel", result.Text);
        Assert.AreEqual(Samples.Id(4).ToString(), result.Value);
    }

    [TestMethod]
    public void HomeSportOptionsToSelectListItem_SelectedWhenTheIdMatches()
    {
        var source = new HomeSportOptionsResponseModel { Id = Samples.Id(4), Name = "Padel" };

        var result = CreateBuilder().HomeSportOptionsToSelectListItem(source, Samples.Id(4));

        Assert.IsTrue(result.Selected);
    }

    [TestMethod]
    public void HomeSportOptionsToSelectListItem_NotSelectedWhenAnotherSportIsSelected()
    {
        var source = new HomeSportOptionsResponseModel { Id = Samples.Id(4), Name = "Padel" };

        var result = CreateBuilder().HomeSportOptionsToSelectListItem(source, Samples.Id(5));

        Assert.IsFalse(result.Selected);
    }

    [TestMethod]
    public void HomeSportOptionsToSelectListItem_NotSelectedWhenNoSportIsSelected()
    {
        var source = new HomeSportOptionsResponseModel { Id = Samples.Id(4), Name = "Padel" };

        var result = CreateBuilder().HomeSportOptionsToSelectListItem(source, null);

        Assert.IsFalse(result.Selected);
    }

    // ---- HomeSearchToRequestData

    [TestMethod]
    public void HomeSearchToRequestData_CopiesTheSportAndTheCity()
    {
        var source = new HomeViewModel { SportId = Samples.Id(2), City = "Varna" };

        var result = CreateBuilder().HomeSearchToRequestData(source);

        Assert.AreEqual(Samples.Id(2), result.SportId);
        Assert.AreEqual("Varna", result.City);
    }

    [TestMethod]
    public void HomeSearchToRequestData_ParsesAnIsoDate()
    {
        var result = CreateBuilder().HomeSearchToRequestData(new HomeViewModel { From = "2026-12-24" });

        Assert.AreEqual(new DateOnly(2026, 12, 24), result.From);
    }

    [TestMethod]
    [DataRow((string?)null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("not a date")]
    [DataRow("2026-13-45")]
    public void HomeSearchToRequestData_MissingOrInvalidDate_GivesNull(string? from)
    {
        var result = CreateBuilder().HomeSearchToRequestData(new HomeViewModel { From = from });

        Assert.IsNull(result.From);
    }

    [TestMethod]
    public void HomeSearchToRequestData_EmptyForm_GivesAnEmptySearch()
    {
        var result = CreateBuilder().HomeSearchToRequestData(new HomeViewModel());

        Assert.IsNull(result.SportId);
        Assert.IsNull(result.City);
        Assert.IsNull(result.From);
    }

    // ---- HomeMatchCardToViewModel

    [TestMethod]
    public void HomeMatchCardToViewModel_MapsThePlainFields()
    {
        var result = CreateBuilder().HomeMatchCardToViewModel(Samples.HomeCard(6));

        Assert.AreEqual(Samples.Id(6), result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(14, result.Joined);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(3, result.Waitlisted);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(MatchStatus.Open, result.Status);
    }

    [TestMethod]
    public void HomeMatchCardToViewModel_SlugIsBuiltFromTheTitle()
    {
        var result = CreateBuilder().HomeMatchCardToViewModel(Samples.HomeCard(title: "Five-a-side: Friday!"));

        Assert.AreEqual(Slug.Create("Five-a-side: Friday!"), result.Slug);
    }

    [TestMethod]
    public void HomeMatchCardToViewModel_StartTimeIsTheDateAndTheStartCombinedAndShortFormatted()
    {
        var result = CreateBuilder().HomeMatchCardToViewModel(Samples.HomeCard());

        Assert.AreEqual("SDT[2026-11-07 10:00]", result.StartsAt);
        formatter.Verify(f => f.ShortDateTime(new DateTime(2026, 11, 7, 10, 0, 0)), Times.Once);
    }

    [TestMethod]
    public void HomeMatchCardToViewModel_PriceIsFormattedByTheFormatter()
    {
        var result = CreateBuilder().HomeMatchCardToViewModel(Samples.HomeCard());

        Assert.AreEqual("P[7.5]", result.PricePerPlayer);
        formatter.Verify(f => f.Price(7.5m), Times.Once);
    }

    [TestMethod]
    public void HomeMatchCardToViewModel_IconIsTheCssClassOfTheSportIcon()
    {
        var result = CreateBuilder().HomeMatchCardToViewModel(Samples.HomeCard(icon: SportIcon.Rugby));

        Assert.AreEqual(SportIcon.Rugby.ToCssClass(), result.SportIcon);
    }

    [TestMethod]
    public void HomeMatchCardToViewModel_NoMinimumSkill_StaysNull()
    {
        var result = CreateBuilder().HomeMatchCardToViewModel(Samples.HomeCard(minSkill: null));

        Assert.IsNull(result.MinSkill);
    }

    // ---- HomeToViewModel

    private static HomeResponseModel CreateResponse(
        IReadOnlyList<HomeSportOptionsResponseModel> options,
        params HomeMatchCardResponseModel[] cards)
    {
        return new HomeResponseModel
        {
            Page = Samples.PageOf(cards),
            SportOptions = options
        };
    }

    [TestMethod]
    public void HomeToViewModel_ReturnsTheSameModelInstance()
    {
        var model = new HomeViewModel();

        var result = CreateBuilder().HomeToViewModel(model, CreateResponse([]));

        Assert.AreSame(model, result);
    }

    [TestMethod]
    public void HomeToViewModel_FillsThePageWithMappedCards()
    {
        var model = new HomeViewModel();
        var response = CreateResponse([], Samples.HomeCard(1), Samples.HomeCard(2));

        var result = CreateBuilder().HomeToViewModel(model, response);

        Assert.IsNotNull(result.Page);
        CollectionAssert.AreEqual(
            new[] { Samples.Id(1), Samples.Id(2) },
            result.Page.PageItems.Select(x => x.Id).ToArray());
        Assert.AreEqual(2, result.Page.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public void HomeToViewModel_FillsTheSportOptionsAndSelectsTheFilteredSport()
    {
        var options = new[]
        {
            new HomeSportOptionsResponseModel { Id = Samples.Id(1), Name = "Football" },
            new HomeSportOptionsResponseModel { Id = Samples.Id(2), Name = "Padel" },
            new HomeSportOptionsResponseModel { Id = Samples.Id(3), Name = "Rugby" }
        };
        var model = new HomeViewModel { SportId = Samples.Id(2) };

        var result = CreateBuilder().HomeToViewModel(model, CreateResponse(options));

        var items = result.SportOptions.ToList();
        CollectionAssert.AreEqual(new[] { "Football", "Padel", "Rugby" }, items.Select(x => x.Text).ToArray());
        CollectionAssert.AreEqual(new[] { false, true, false }, items.Select(x => x.Selected).ToArray());
    }

    [TestMethod]
    public void HomeToViewModel_KeepsTheSearchFieldsThatTheUserTyped()
    {
        var model = new HomeViewModel { City = "Varna", From = "2026-12-01" };

        var result = CreateBuilder().HomeToViewModel(model, CreateResponse([]));

        Assert.AreEqual("Varna", result.City);
        Assert.AreEqual("2026-12-01", result.From);
    }
}
