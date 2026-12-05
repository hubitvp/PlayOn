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
using PlayOn.Services.Data.AdminSports.ResponseModels;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class AdminSportDataBuilderTests
{
    private readonly AdminSportDataBuilder builder = new();

    // ---- Paging (inherited from AdminDataBuilder)

    [TestMethod]
    public void PageInputToPageRequestData_KeepsThePageNumberButUsesTheAdminPageSize()
    {
        var input = new PageInputModel { PageNumber = 4, PageSize = 2 };

        var result = builder.PageInputToPageRequestData(input);

        Assert.AreEqual(4, result.PageNumber);
        Assert.AreEqual(PaginationConstants.AdminPageSize, result.PageSize);
    }

    // ---- SportQueryToRequestData

    [TestMethod]
    [DataRow("padel")]
    [DataRow("")]
    [DataRow((string?)null)]
    public void SportQueryToRequestData_CopiesTheSearchTerm(string? search)
    {
        var result = builder.SportQueryToRequestData(new AdminSportSearchInputModel { Search = search });

        Assert.AreEqual(search, result.Search);
    }

    // ---- SportListToViewModel

    [TestMethod]
    public void SportListToViewModel_CopiesTheSearchTermAndMapsThePage()
    {
        var servicePage = new PageResult<AdminSportResponseModel>(
            new[] { Samples.AdminSport(1), Samples.AdminSport(2) },
            new PageInfo(2, 10, 12));
        var input = new AdminSportSearchInputModel { Search = "ball" };

        var result = builder.SportListToViewModel(servicePage, input);

        Assert.AreEqual("ball", result.Search);
        Assert.AreEqual(2, result.Page.PageItems.Count);
        Assert.AreEqual(Samples.Id(1), result.Page.PageItems[0].Id);
        Assert.AreEqual(Samples.Id(2), result.Page.PageItems[1].Id);
        Assert.AreEqual(2, result.Page.PageInfo.PageNumber);
        Assert.AreEqual(12, result.Page.PageInfo.TotalItemsCount);
        Assert.AreEqual(2, result.Page.PageInfo.TotalPages);
    }

    [TestMethod]
    public void SportListToViewModel_NoSearchTerm_StaysNull()
    {
        var result = builder.SportListToViewModel(
            Samples.PageOf<AdminSportResponseModel>(),
            new AdminSportSearchInputModel());

        Assert.IsNull(result.Search);
        Assert.AreEqual(0, result.Page.PageItems.Count);
    }

    // ---- SportToViewModel

    [TestMethod]
    public void SportToViewModel_MapsEveryField()
    {
        var source = Samples.AdminSport(3, courts: 2, matches: 5, preferences: 8, icon: SportIcon.Basketball);

        var result = builder.SportToViewModel(source);

        Assert.AreEqual(Samples.Id(3), result.Id);
        Assert.AreEqual("Basketball", result.Name);
        Assert.AreEqual(4, result.DefaultMinPlayers);
        Assert.AreEqual(10, result.DefaultMaxPlayers);
        Assert.AreEqual(2, result.CourtsCount);
        Assert.AreEqual(5, result.MatchesCount);
        Assert.AreEqual(8, result.PreferencesCount);
    }

    [TestMethod]
    public void SportToViewModel_IconIsTheCssClassOfTheSportIcon()
    {
        var result = builder.SportToViewModel(Samples.AdminSport(icon: SportIcon.Basketball));

        Assert.AreEqual(SportIcon.Basketball.ToCssClass(), result.IconCss);
        Assert.AreNotEqual(SportIcon.TrophyDefault.ToCssClass(), result.IconCss);
    }

    [TestMethod]
    [DataRow(0, 0, 0, true)]
    [DataRow(1, 0, 0, false)]
    [DataRow(0, 1, 0, false)]
    [DataRow(0, 0, 1, false)]
    [DataRow(2, 3, 4, false)]
    public void SportToViewModel_CanDelete_OnlyWhenNothingUsesTheSport(
        int courts,
        int matches,
        int preferences,
        bool expected)
    {
        var result = builder.SportToViewModel(Samples.AdminSport(1, courts, matches, preferences));

        Assert.AreEqual(expected, result.CanDelete);
    }

    // ---- SportToFormViewModel and form to request data

    [TestMethod]
    public void SportToFormViewModel_MapsTheEditableFieldsAndTheId()
    {
        var source = new AdminSportEditResponseModel
        {
            Id = Samples.Id(9),
            Name = "Handball",
            Icon = SportIcon.Handball,
            DefaultMinPlayers = 8,
            DefaultMaxPlayers = 14
        };

        var result = builder.SportToFormViewModel(source);

        Assert.AreEqual(Samples.Id(9), result.Id);
        Assert.AreEqual("Handball", result.Name);
        Assert.AreEqual(SportIcon.Handball, result.Icon);
        Assert.AreEqual(8, result.DefaultMinPlayers);
        Assert.AreEqual(14, result.DefaultMaxPlayers);
    }

    private static AdminSportFormViewModel CreateForm()
    {
        return new AdminSportFormViewModel
        {
            Id = Samples.Id(77),
            Name = "Rugby",
            Icon = SportIcon.Rugby,
            DefaultMinPlayers = 10,
            DefaultMaxPlayers = 30
        };
    }

    [TestMethod]
    public void SportFormToCreateRequestData_MapsTheFormFields()
    {
        var result = builder.SportFormToCreateRequestData(CreateForm());

        Assert.AreEqual("Rugby", result.Name);
        Assert.AreEqual(SportIcon.Rugby, result.Icon);
        Assert.AreEqual(10, result.DefaultMinPlayers);
        Assert.AreEqual(30, result.DefaultMaxPlayers);
    }

    [TestMethod]
    public void SportFormToUpdateRequestData_UsesTheSportIdArgumentInsteadOfTheFormId()
    {
        var result = builder.SportFormToUpdateRequestData(Samples.Id(5), CreateForm());

        Assert.AreEqual(Samples.Id(5), result.SportId);
        Assert.AreEqual("Rugby", result.Name);
        Assert.AreEqual(SportIcon.Rugby, result.Icon);
        Assert.AreEqual(10, result.DefaultMinPlayers);
        Assert.AreEqual(30, result.DefaultMaxPlayers);
    }

    [TestMethod]
    public void SportFormToUpdateRequestData_FormWithoutId_StillGetsTheSportId()
    {
        var form = CreateForm();
        form.Id = null;

        var result = builder.SportFormToUpdateRequestData(Samples.Id(5), form);

        Assert.AreEqual(Samples.Id(5), result.SportId);
    }
}
