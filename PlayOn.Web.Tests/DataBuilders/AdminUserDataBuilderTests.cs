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
using PlayOn.Services.Data.AdminUsers.ResponseModels;

namespace PlayOn.Web.Tests.DataBuilders;

[TestClass]
public class AdminUserDataBuilderTests
{
    private readonly AdminUserDataBuilder builder = new();

    [TestMethod]
    public void PageInputToPageRequestData_UsesTheAdminPageSize()
    {
        var result = builder.PageInputToPageRequestData(new PageInputModel { PageNumber = 2, PageSize = 3 });

        Assert.AreEqual(2, result.PageNumber);
        Assert.AreEqual(PaginationConstants.AdminPageSize, result.PageSize);
    }

    [TestMethod]
    [DataRow("alex", UserStatusFilter.All)]
    [DataRow("alex", UserStatusFilter.Active)]
    [DataRow(null, UserStatusFilter.Inactive)]
    public void UserQueryToRequestData_CopiesTheSearchAndTheStatus(string? search, UserStatusFilter status)
    {
        var input = new AdminUserSearchInputModel { Search = search, Status = status };

        var result = builder.UserQueryToRequestData(input);

        Assert.AreEqual(search, result.Search);
        Assert.AreEqual(status, result.Status);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void UserStatusToRequestData_MapsTheThreeValues(bool isActive)
    {
        var result = builder.UserStatusToRequestData(Samples.Id(1), Samples.Id(2), isActive);

        Assert.AreEqual(Samples.Id(1), result.UserId);
        Assert.AreEqual(Samples.Id(2), result.ActorId);
        Assert.AreEqual(isActive, result.IsActive);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void UserRoleToRequestData_MapsTheThreeValues(bool isAdministrator)
    {
        var result = builder.UserRoleToRequestData(Samples.Id(1), Samples.Id(2), isAdministrator);

        Assert.AreEqual(Samples.Id(1), result.UserId);
        Assert.AreEqual(Samples.Id(2), result.ActorId);
        Assert.AreEqual(isAdministrator, result.IsAdministrator);
    }

    [TestMethod]
    public void UserListToViewModel_CopiesSearchAndStatusAndMapsThePage()
    {
        var servicePage = Samples.PageOf(Samples.AdminUser(1), Samples.AdminUser(2));
        var input = new AdminUserSearchInputModel { Search = "alex", Status = UserStatusFilter.Active };

        var result = builder.UserListToViewModel(servicePage, input, Samples.Id(2));

        Assert.AreEqual("alex", result.Search);
        Assert.AreEqual(UserStatusFilter.Active, result.Status);
        Assert.AreEqual(2, result.Page.PageItems.Count);
        Assert.AreEqual(1, result.Page.PageInfo.TotalPages);
    }

    [TestMethod]
    public void UserListToViewModel_MarksOnlyTheCurrentUser()
    {
        var servicePage = Samples.PageOf(Samples.AdminUser(1), Samples.AdminUser(2), Samples.AdminUser(3));

        var result = builder.UserListToViewModel(servicePage, new AdminUserSearchInputModel(), Samples.Id(2));

        CollectionAssert.AreEqual(
            new[] { false, true, false },
            result.Page.PageItems.Select(x => x.IsCurrentUser).ToArray());
    }

    [TestMethod]
    public void UserListToViewModel_CurrentUserNotOnThePage_MarksNobody()
    {
        var servicePage = Samples.PageOf(Samples.AdminUser(1), Samples.AdminUser(2));

        var result = builder.UserListToViewModel(servicePage, new AdminUserSearchInputModel(), Samples.Id(99));

        Assert.IsFalse(result.Page.PageItems.Any(x => x.IsCurrentUser));
    }

    [TestMethod]
    public void UserToViewModel_MapsEveryField()
    {
        var source = Samples.AdminUser(4, "alex@example.com", 92, isActive: false, isAdministrator: true);

        var result = builder.UserToViewModel(source, Samples.Id(9));

        Assert.AreEqual(Samples.Id(4), result.Id);
        Assert.AreEqual("Alex Morgan", result.DisplayName);
        Assert.AreEqual("alex@example.com", result.Email);
        Assert.AreEqual("Sofia", result.City);
        Assert.IsFalse(result.IsActive);
        Assert.IsTrue(result.IsAdministrator);
        Assert.IsFalse(result.IsCurrentUser);
        Assert.AreEqual(24, result.MatchesPlayed);
        Assert.AreEqual("92%", result.Reliability);
    }

    [TestMethod]
    public void UserToViewModel_SameIdAsTheCurrentUser_IsMarkedAsCurrentUser()
    {
        var result = builder.UserToViewModel(Samples.AdminUser(4), Samples.Id(4));

        Assert.IsTrue(result.IsCurrentUser);
    }

    [TestMethod]
    public void UserToViewModel_MissingEmail_BecomesAnEmptyString()
    {
        var result = builder.UserToViewModel(Samples.AdminUser(email: null), Guid.Empty);

        Assert.AreEqual(string.Empty, result.Email);
    }

    [TestMethod]
    [DataRow(100, "100%")]
    [DataRow(0, "0%")]
    [DataRow(67, "67%")]
    public void UserToViewModel_Reliability_IsThePercentageWithASign(int score, string expected)
    {
        var result = builder.UserToViewModel(Samples.AdminUser(reliability: score), Guid.Empty);

        Assert.AreEqual(expected, result.Reliability);
    }

    [TestMethod]
    public void UserToViewModel_NoReliabilityScore_ShowsADash()
    {
        var result = builder.UserToViewModel(Samples.AdminUser(reliability: null), Guid.Empty);

        Assert.AreEqual("-", result.Reliability);
    }
}
