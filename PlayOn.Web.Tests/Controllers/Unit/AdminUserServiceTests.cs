using Microsoft.AspNetCore.Identity;
using Moq;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminUsers.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class AdminUserServiceTests
{
    private sealed class Fixture
    {
        public Fixture(
            IEnumerable<ApplicationUser>? users = null,
            IEnumerable<ApplicationRole>? roles = null,
            IEnumerable<IdentityUserRole<Guid>>? userRoles = null)
        {
            Users = new RepositoryMock<ApplicationUser>(users);
            Roles = new RepositoryMock<ApplicationRole>(roles);
            UserRoles = new RepositoryMock<IdentityUserRole<Guid>>(userRoles);

            // UserManager is a concrete class: it is mocked on top of a mocked store, so nothing real is touched.
            UserManager = new Mock<UserManager<ApplicationUser>>(
                new Mock<IUserStore<ApplicationUser>>().Object,
                null!, null!, null!, null!, null!, null!, null!, null!);

            Sut = new AdminUserService(
                Users.Object,
                Roles.Object,
                UserRoles.Object,
                UserManager.Object);
        }

        public RepositoryMock<ApplicationUser> Users { get; }

        public RepositoryMock<ApplicationRole> Roles { get; }

        public RepositoryMock<IdentityUserRole<Guid>> UserRoles { get; }

        public Mock<UserManager<ApplicationUser>> UserManager { get; }

        public AdminUserService Sut { get; }

        public void UserManagerFinds(ApplicationUser user)
        {
            UserManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        }

        public void UserManagerSaysAdministrator(ApplicationUser user, bool isAdministrator)
        {
            UserManager.Setup(x => x.IsInRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(isAdministrator);
        }
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    private static ApplicationRole AdministratorRole()
        => new(RoleNames.Administrator) { Id = Guid.NewGuid() };

    // ---------- GetUsersAsync ----------

    [TestMethod]
    public async Task GetUsersAsync_NullQuery_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => f.Sut.GetUsersAsync(null!, Page()));
    }

    [TestMethod]
    public async Task GetUsersAsync_SearchTermTooLong_ReturnsInvalidInputWithoutQuerying()
    {
        var f = new Fixture(new[] { TestData.NewUser() });
        var query = new AdminUserQueryRequestData { Search = new string('x', MatchRules.SearchTermMaxLength + 1) };

        var response = await f.Sut.GetUsersAsync(query, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        f.Users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetUsersAsync_UndefinedStatusFilter_ReturnsInvalidInput()
    {
        var f = new Fixture(new[] { TestData.NewUser() });
        var query = new AdminUserQueryRequestData { Status = (UserStatusFilter)999 };

        var response = await f.Sut.GetUsersAsync(query, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.IsTrue(response.Errors.Any());
    }

    [TestMethod]
    public async Task GetUsersAsync_ReturnsUsersOrderedByDisplayNameWithMappedFields()
    {
        var zoe = TestData.NewUser("Zoe", "Varna", email: "zoe@example.com");
        zoe.MatchesPlayed = 7;
        zoe.ReliabilityScore = 90;
        var adam = TestData.NewUser("Adam", "Sofia", email: "adam@example.com");
        var f = new Fixture(new[] { zoe, adam });

        var response = await f.Sut.GetUsersAsync(new AdminUserQueryRequestData(), Page());

        ResponseAssert.Succeeded(response);
        var items = response.ResponseData.PageItems;
        CollectionAssert.AreEqual(new[] { "Adam", "Zoe" }, items.Select(x => x.DisplayName).ToList());

        var mapped = items[1];
        Assert.AreEqual(zoe.Id, mapped.Id);
        Assert.AreEqual("zoe@example.com", mapped.Email);
        Assert.AreEqual("Varna", mapped.City);
        Assert.IsTrue(mapped.IsActive);
        Assert.AreEqual(7, mapped.MatchesPlayed);
        Assert.AreEqual(90, mapped.ReliabilityScore);
    }

    [TestMethod]
    public async Task GetUsersAsync_FlagsAdministratorsUsingTheRoleTables()
    {
        var admin = TestData.NewUser("Admin Anna");
        var regular = TestData.NewUser("Regular Rob");
        var adminRole = AdministratorRole();
        var otherRole = new ApplicationRole("Moderator") { Id = Guid.NewGuid() };
        var f = new Fixture(
            users: new[] { admin, regular },
            roles: new[] { adminRole, otherRole },
            userRoles: new[]
            {
                new IdentityUserRole<Guid> { UserId = admin.Id, RoleId = adminRole.Id },
                new IdentityUserRole<Guid> { UserId = regular.Id, RoleId = otherRole.Id }
            });

        var response = await f.Sut.GetUsersAsync(new AdminUserQueryRequestData(), Page());

        var items = response.ResponseData.PageItems.ToDictionary(x => x.DisplayName);
        Assert.IsTrue(items["Admin Anna"].IsAdministrator);
        Assert.IsFalse(items["Regular Rob"].IsAdministrator);
    }

    [TestMethod]
    public async Task GetUsersAsync_WhenAdministratorRoleDoesNotExist_NobodyIsAnAdministrator()
    {
        var user = TestData.NewUser();
        var f = new Fixture(users: new[] { user });

        var response = await f.Sut.GetUsersAsync(new AdminUserQueryRequestData(), Page());

        Assert.IsFalse(response.ResponseData.PageItems.Single().IsAdministrator);
        f.UserRoles.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetUsersAsync_WithNoUsers_DoesNotLookUpRoles()
    {
        var f = new Fixture();

        var response = await f.Sut.GetUsersAsync(new AdminUserQueryRequestData(), Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        f.Roles.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
        f.UserRoles.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    [DataRow("Anna")]
    [DataRow("Plovdiv")]
    [DataRow("anna@mail.test")]
    public async Task GetUsersAsync_SearchMatchesDisplayNameCityOrEmail(string term)
    {
        var anna = TestData.NewUser("Anna", "Plovdiv", email: "anna@mail.test");
        var boris = TestData.NewUser("Boris", "Sofia", email: "boris@other.test");
        var f = new Fixture(new[] { anna, boris });

        var response = await f.Sut.GetUsersAsync(
            new AdminUserQueryRequestData { Search = $"  {term} " },
            Page());

        CollectionAssert.AreEqual(
            new[] { "Anna" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    [TestMethod]
    public async Task GetUsersAsync_SearchSkipsUsersWithoutEmailInsteadOfFailing()
    {
        var withoutEmail = TestData.NewUser("NoMail", "Sofia");
        withoutEmail.Email = null;
        var f = new Fixture(new[] { withoutEmail });

        var response = await f.Sut.GetUsersAsync(
            new AdminUserQueryRequestData { Search = "somebody@example.com" },
            Page());

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
    }

    [TestMethod]
    public async Task GetUsersAsync_ActiveFilter_ReturnsOnlyActiveUsers()
    {
        var f = new Fixture(new[]
        {
            TestData.NewUser("Active", isActive: true),
            TestData.NewUser("Inactive", isActive: false)
        });

        var response = await f.Sut.GetUsersAsync(
            new AdminUserQueryRequestData { Status = UserStatusFilter.Active },
            Page());

        CollectionAssert.AreEqual(
            new[] { "Active" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    [TestMethod]
    public async Task GetUsersAsync_InactiveFilter_ReturnsOnlyInactiveUsers()
    {
        var f = new Fixture(new[]
        {
            TestData.NewUser("Active", isActive: true),
            TestData.NewUser("Inactive", isActive: false)
        });

        var response = await f.Sut.GetUsersAsync(
            new AdminUserQueryRequestData { Status = UserStatusFilter.Inactive },
            Page());

        CollectionAssert.AreEqual(
            new[] { "Inactive" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    [TestMethod]
    public async Task GetUsersAsync_AllFilter_ReturnsActiveAndInactiveUsers()
    {
        var f = new Fixture(new[]
        {
            TestData.NewUser("Active", isActive: true),
            TestData.NewUser("Inactive", isActive: false)
        });

        var response = await f.Sut.GetUsersAsync(
            new AdminUserQueryRequestData { Status = UserStatusFilter.All },
            Page());

        Assert.AreEqual(2, response.ResponseData.PageItems.Count);
    }

    [TestMethod]
    public async Task GetUsersAsync_SecondPage_ReturnsTheRemainingUsers()
    {
        var users = Enumerable.Range(1, 5).Select(i => TestData.NewUser($"User {i}")).ToList();
        var f = new Fixture(users);

        var response = await f.Sut.GetUsersAsync(new AdminUserQueryRequestData(), Page(number: 2, size: 2));

        Assert.AreEqual(2, response.ResponseData.PageItems.Count);
        Assert.AreEqual(2, response.ResponseData.PageInfo.PageNumber);
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------- SetActiveAsync ----------

    [TestMethod]
    public async Task SetActiveAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.SetActiveAsync(null!));
    }

    [TestMethod]
    public async Task SetActiveAsync_EmptyIds_ReturnsInvalidInput()
    {
        var f = new Fixture();

        var response = await f.Sut.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = Guid.Empty, ActorId = Guid.Empty, IsActive = false });

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Users.SaveCount);
    }

    [TestMethod]
    public async Task SetActiveAsync_AdministratorDeactivatingThemselves_ReturnsConflict()
    {
        var admin = TestData.NewUser("Admin");
        var f = new Fixture(new[] { admin });

        var response = await f.Sut.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = admin.Id, ActorId = admin.Id, IsActive = false });

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminUserMessages.CannotDeactivateSelf, response);
        Assert.IsTrue(admin.IsActive);
        Assert.AreEqual(0, f.Users.SaveCount);
    }

    [TestMethod]
    public async Task SetActiveAsync_UnknownUser_ReturnsNotFound()
    {
        var f = new Fixture(new[] { TestData.NewUser() });

        var response = await f.Sut.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = Guid.NewGuid(), ActorId = Guid.NewGuid(), IsActive = false });

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task SetActiveAsync_UserAlreadyInTheRequestedState_SucceedsWithoutSavingOrTouchingTheSecurityStamp()
    {
        var user = TestData.NewUser(isActive: true);
        var f = new Fixture(new[] { user });

        var response = await f.Sut.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsActive = true });

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        Assert.AreEqual(0, f.Users.SaveCount);
        f.UserManager.Verify(x => x.UpdateSecurityStampAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    [TestMethod]
    public async Task SetActiveAsync_Deactivation_SavesAndInvalidatesTheUsersSessions()
    {
        var user = TestData.NewUser(isActive: true);
        var f = new Fixture(new[] { user });

        var response = await f.Sut.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsActive = false });

        ResponseAssert.Succeeded(response);
        Assert.IsFalse(user.IsActive);
        Assert.AreEqual(1, f.Users.SaveCount);
        f.UserManager.Verify(x => x.UpdateSecurityStampAsync(user), Times.Once);
    }

    [TestMethod]
    public async Task SetActiveAsync_Activation_SavesWithoutResettingTheSecurityStamp()
    {
        var user = TestData.NewUser(isActive: false);
        var f = new Fixture(new[] { user });

        var response = await f.Sut.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsActive = true });

        ResponseAssert.Succeeded(response);
        Assert.IsTrue(user.IsActive);
        Assert.AreEqual(1, f.Users.SaveCount);
        f.UserManager.Verify(x => x.UpdateSecurityStampAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    // ---------- SetAdministratorAsync ----------

    [TestMethod]
    public async Task SetAdministratorAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.SetAdministratorAsync(null!));
    }

    [TestMethod]
    public async Task SetAdministratorAsync_EmptyIds_ReturnsInvalidInput()
    {
        var f = new Fixture();

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = Guid.Empty, ActorId = Guid.Empty, IsAdministrator = true });

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_AdministratorRemovingTheirOwnRights_ReturnsConflict()
    {
        var admin = TestData.NewUser("Admin");
        var f = new Fixture();

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = admin.Id, ActorId = admin.Id, IsAdministrator = false });

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminUserMessages.CannotRemoveOwnAdminRights, response);
        f.UserManager.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_UnknownUser_ReturnsNotFound()
    {
        var f = new Fixture();
        f.UserManager.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = Guid.NewGuid(), ActorId = Guid.NewGuid(), IsAdministrator = true });

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task SetAdministratorAsync_UserAlreadyHasTheRequestedRole_SucceedsWithoutChangingRoles(bool isAdministrator)
    {
        var user = TestData.NewUser();
        var f = new Fixture();
        f.UserManagerFinds(user);
        f.UserManagerSaysAdministrator(user, isAdministrator);

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsAdministrator = isAdministrator });

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        f.UserManager.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        f.UserManager.Verify(x => x.RemoveFromRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_GrantingTheRole_AddsTheUserToTheAdministratorRole()
    {
        var user = TestData.NewUser();
        var f = new Fixture();
        f.UserManagerFinds(user);
        f.UserManagerSaysAdministrator(user, false);
        f.UserManager.Setup(x => x.AddToRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsAdministrator = true });

        ResponseAssert.Succeeded(response);
        f.UserManager.Verify(x => x.AddToRoleAsync(user, RoleNames.Administrator), Times.Once);
        f.UserManager.Verify(x => x.RemoveFromRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_RevokingTheRole_RemovesTheUserFromTheAdministratorRole()
    {
        var user = TestData.NewUser();
        var f = new Fixture();
        f.UserManagerFinds(user);
        f.UserManagerSaysAdministrator(user, true);
        f.UserManager.Setup(x => x.RemoveFromRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsAdministrator = false });

        ResponseAssert.Succeeded(response);
        f.UserManager.Verify(x => x.RemoveFromRoleAsync(user, RoleNames.Administrator), Times.Once);
        f.UserManager.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenIdentityRejectsTheChange_ReturnsConflictWithItsErrors()
    {
        var user = TestData.NewUser();
        var f = new Fixture();
        f.UserManagerFinds(user);
        f.UserManagerSaysAdministrator(user, false);
        f.UserManager
            .Setup(x => x.AddToRoleAsync(user, RoleNames.Administrator))
            .ReturnsAsync(IdentityResult.Failed(
                new IdentityError { Description = "First problem." },
                new IdentityError { Description = "Second problem." }));

        var response = await f.Sut.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = Guid.NewGuid(), IsAdministrator = true });

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(
            string.Join(TextSeparators.Space, "First problem.", "Second problem."),
            response);
    }
}
