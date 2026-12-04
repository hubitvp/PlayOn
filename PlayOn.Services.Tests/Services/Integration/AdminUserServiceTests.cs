using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moq;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminUsers.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Integration;

/// <summary>Provides tests for AdminUserServiceTests.</summary>
[TestClass]
public sealed class AdminUserServiceTests : PlayOnServiceTest
{
    private Mock<UserManager<ApplicationUser>> userManager = null!;
    private readonly ApplicationUser admin = TestData.NewUser("Admin", email: "admin@playon.test");

    /// <summary>Provides RegisterServices behavior.</summary>
    protected override void RegisterServices(IServiceCollection services)
    {
        base.RegisterServices(services);

        userManager = new Mock<UserManager<ApplicationUser>>(
            Mock.Of<IUserStore<ApplicationUser>>(), null!, null!, null!, null!, null!, null!, null!, null!);
        userManager.Setup(x => x.UpdateSecurityStampAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        services.AddSingleton(userManager.Object);
    }

    private static async Task<(PlayOnDbContext DbContext, IAdminUserService AdminUserService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var adminUserService = serviceProvider.GetRequiredService<IAdminUserService>();
        return (dbContext, adminUserService);
    }

    private static ApplicationUser AddUser(PlayOnDbContext dbContext, ApplicationUser user)
    {
        dbContext.Add(user);
        dbContext.SaveChanges();
        return user;
    }

    private static void MakeAdministrators(PlayOnDbContext dbContext, params ApplicationUser[] users)
    {
        var role = new ApplicationRole(RoleNames.Administrator) { Id = Guid.NewGuid() };
        dbContext.Add(role);

        foreach (var user in users)
        {
            dbContext.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = role.Id });
        }

        dbContext.SaveChanges();
    }

    // ---------------- GetUsersAsync ----------------

    /// <summary>Verifies GetUsersAsync NullQuery Throws behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_NullQuery_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => adminUserService.GetUsersAsync(null!, new PageRequestData()));
    }

    /// <summary>Verifies GetUsersAsync TooLongSearch IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_TooLongSearch_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var query = new AdminUserQueryRequestData { Search = new string('a', MatchRules.SearchTermMaxLength + 1) };

        var response = await adminUserService.GetUsersAsync(query, new PageRequestData());

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies GetUsersAsync UndefinedStatusFilter IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_UndefinedStatusFilter_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var query = new AdminUserQueryRequestData { Status = (UserStatusFilter)99 };

        var response = await adminUserService.GetUsersAsync(query, new PageRequestData());

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies GetUsersAsync ReturnsAllUsersOrderedByDisplayName behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_ReturnsAllUsersOrderedByDisplayName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddUser(dbContext, TestData.NewUser("Charlie"));
        AddUser(dbContext, TestData.NewUser("Alice"));
        AddUser(dbContext, TestData.NewUser("Bob"));

        var response = await adminUserService.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(
            new[] { "Alice", "Bob", "Charlie" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    private static void AddSearchableUsers(PlayOnDbContext dbContext)
    {
        AddUser(dbContext, TestData.NewUser("Maria", city: "Plovdiv"));
        AddUser(dbContext, TestData.NewUser("Ivan", city: "Maribor"));
        AddUser(dbContext, TestData.NewUser("Petar", city: "Varna", email: "petar@maria.test"));
        AddUser(dbContext, TestData.NewUser("Georgi", city: "Sofia", email: "georgi@playon.test"));
    }

    /// <summary>Verifies GetUsersAsync SearchMatchesDisplayNameAndCity behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_SearchMatchesDisplayNameAndCity()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddSearchableUsers(dbContext);

        var response = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Search = "Mari" }, new PageRequestData());

        // "Maria" by display name, "Ivan" by city (Maribor); the e-mail of Petar contains "maria", not "Mari".
        CollectionAssert.AreEqual(
            new[] { "Ivan", "Maria" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    /// <summary>Verifies GetUsersAsync SearchMatchesEmail behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_SearchMatchesEmail()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddSearchableUsers(dbContext);

        var response = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Search = "@maria" }, new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { "Petar" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    /// <summary>Verifies GetUsersAsync SearchTrimsSurroundingSpaces behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_SearchTrimsSurroundingSpaces()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddSearchableUsers(dbContext);

        var trimmed = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Search = "  Mari   " }, new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { "Ivan", "Maria" },
            trimmed.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
    }

    /// <summary>Verifies GetUsersAsync SearchWithoutMatches ReturnsAnEmptyPage behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_SearchWithoutMatches_ReturnsAnEmptyPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddSearchableUsers(dbContext);

        var response = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Search = "nobody" }, new PageRequestData());

        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
        Assert.AreEqual(0, response.ResponseData.PageInfo.TotalItemsCount);
    }

    /// <summary>Verifies GetUsersAsync StatusFilter ReturnsOnlyActiveOrInactiveUsers behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_StatusFilter_ReturnsOnlyActiveOrInactiveUsers()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddUser(dbContext, TestData.NewUser("Active one", isActive: true));
        AddUser(dbContext, TestData.NewUser("Active two", isActive: true));
        AddUser(dbContext, TestData.NewUser("Inactive", isActive: false));

        var active = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Status = UserStatusFilter.Active }, new PageRequestData());
        var inactive = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Status = UserStatusFilter.Inactive }, new PageRequestData());
        var all = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData { Status = UserStatusFilter.All }, new PageRequestData());

        Assert.AreEqual(2, active.ResponseData.PageItems.Count);
        Assert.AreEqual("Inactive", inactive.ResponseData.PageItems.Single().DisplayName);
        Assert.AreEqual(3, all.ResponseData.PageItems.Count);
    }

    /// <summary>Verifies GetUsersAsync MarksAdministrators behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_MarksAdministrators()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var first = AddUser(dbContext, TestData.NewUser("A admin"));
        AddUser(dbContext, TestData.NewUser("B regular"));
        var third = AddUser(dbContext, TestData.NewUser("C admin"));
        MakeAdministrators(dbContext, first, third);

        var response = await adminUserService.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { true, false, true },
            response.ResponseData.PageItems.Select(x => x.IsAdministrator).ToList());
    }

    /// <summary>Verifies GetUsersAsync WithoutAnAdministratorRole NobodyIsAdministrator behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_WithoutAnAdministratorRole_NobodyIsAdministrator()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddUser(dbContext, TestData.NewUser("A"));
        AddUser(dbContext, TestData.NewUser("B"));

        var response = await adminUserService.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        Assert.IsFalse(response.ResponseData.PageItems.Any(x => x.IsAdministrator));
    }

    /// <summary>Verifies GetUsersAsync OtherRolesDoNotMakeAnAdministrator behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_OtherRolesDoNotMakeAnAdministrator()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser("A"));
        dbContext.Add(new ApplicationRole(RoleNames.Administrator) { Id = Guid.NewGuid() });
        var userRole = new ApplicationRole(RoleNames.User) { Id = Guid.NewGuid() };
        dbContext.Add(userRole);
        dbContext.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = userRole.Id });
        dbContext.SaveChanges();

        var response = await adminUserService.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        Assert.IsFalse(response.ResponseData.PageItems.Single().IsAdministrator);
    }

    /// <summary>Verifies GetUsersAsync MapsTheUser behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_MapsTheUser()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser("Maria", "Plovdiv", isActive: false, email: "maria@playon.test", matchesPlayed: 12, reliabilityScore: 87));

        var response = await adminUserService.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(user.Id, item.Id);
        Assert.AreEqual("Maria", item.DisplayName);
        Assert.AreEqual("maria@playon.test", item.Email);
        Assert.AreEqual("Plovdiv", item.City);
        Assert.IsFalse(item.IsActive);
        Assert.AreEqual(12, item.MatchesPlayed);
        Assert.AreEqual(87, item.ReliabilityScore);
    }

    /// <summary>Verifies GetUsersAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        for (var i = 1; i <= 5; i++)
        {
            AddUser(dbContext, TestData.NewUser($"User {i}"));
        }

        var response = await adminUserService.GetUsersAsync(
            new AdminUserQueryRequestData(), new PageRequestData { PageNumber = 3, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { "User 5" },
            response.ResponseData.PageItems.Select(x => x.DisplayName).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
    }

    /// <summary>Verifies GetUsersAsync NoUsers ReturnsAnEmptyPage behavior.</summary>
    [TestMethod]
    public async Task GetUsersAsync_NoUsers_ReturnsAnEmptyPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await adminUserService.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(0, response.ResponseData.PageItems.Count);
    }

    // ---------------- SetActiveAsync ----------------

    /// <summary>Provides SetActiveAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => adminUserService.SetActiveAsync(null!));
    }

    /// <summary>Provides SetActiveAsync EmptyUserId IsInvalid behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_EmptyUserId_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = Guid.Empty, ActorId = admin.Id, IsActive = false });

        ResponseAssert.IsInvalid(response, "The user is not valid.");
    }

    /// <summary>Provides SetActiveAsync EmptyActorId IsInvalid behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_EmptyActorId_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = Guid.NewGuid(), ActorId = Guid.Empty, IsActive = false });

        ResponseAssert.IsInvalid(response, "The administrator is not valid.");
    }

    /// <summary>Provides SetActiveAsync DeactivatingYourself IsAConflict behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_DeactivatingYourself_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddUser(dbContext, admin);

        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = admin.Id, ActorId = admin.Id, IsActive = false });

        ResponseAssert.IsConflict(response, AdminUserMessages.CannotDeactivateSelf);
        var persistedUser = await dbContext.Set<ApplicationUser>().AsNoTracking().SingleAsync(x => x.Id == admin.Id);
        Assert.IsTrue(persistedUser.IsActive);
    }

    /// <summary>Provides SetActiveAsync UnknownUser ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_UnknownUser_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = Guid.NewGuid(), ActorId = admin.Id, IsActive = false });

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Provides SetActiveAsync StatusAlreadySet SucceedsWithoutChanges behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_StatusAlreadySet_SucceedsWithoutChanges()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser(isActive: true));

        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = user.Id, ActorId = admin.Id, IsActive = true });

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        var persistedUser = await dbContext.Set<ApplicationUser>().AsNoTracking().SingleAsync(x => x.Id == user.Id);
        Assert.IsTrue(persistedUser.IsActive);
        userManager.Verify(x => x.UpdateSecurityStampAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    /// <summary>Provides SetActiveAsync ActivatingAnInactiveUser SavesWithoutSigningAnyoneOut behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_ActivatingAnInactiveUser_SavesWithoutSigningAnyoneOut()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser(isActive: false));

        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = user.Id, ActorId = admin.Id, IsActive = true });

        ResponseAssert.IsSuccess(response);
        var persistedUser = await dbContext.Set<ApplicationUser>().AsNoTracking().SingleAsync(x => x.Id == user.Id);
        Assert.IsTrue(persistedUser.IsActive);
        userManager.Verify(x => x.UpdateSecurityStampAsync(It.IsAny<ApplicationUser>()), Times.Never);
    }

    /// <summary>Provides SetActiveAsync DeactivatingAnActiveUser SavesAndInvalidatesTheirSessions behavior.</summary>
    [TestMethod]
    public async Task SetActiveAsync_DeactivatingAnActiveUser_SavesAndInvalidatesTheirSessions()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser(isActive: true));

        var response = await adminUserService.SetActiveAsync(
            new AdminUserStatusRequestData { UserId = user.Id, ActorId = admin.Id, IsActive = false });

        ResponseAssert.IsSuccess(response);
        var persistedUser = await dbContext.Set<ApplicationUser>().AsNoTracking().SingleAsync(x => x.Id == user.Id);
        Assert.IsFalse(persistedUser.IsActive);
        userManager.Verify(x => x.UpdateSecurityStampAsync(user), Times.Once);
    }

    // ---------------- SetAdministratorAsync ----------------

    /// <summary>Provides SetAdministratorAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => adminUserService.SetAdministratorAsync(null!));
    }

    /// <summary>Provides SetAdministratorAsync EmptyIds AreInvalid behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_EmptyIds_AreInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var emptyUser = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = Guid.Empty, ActorId = admin.Id, IsAdministrator = true });
        var emptyActor = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = Guid.NewGuid(), ActorId = Guid.Empty, IsAdministrator = true });

        ResponseAssert.IsInvalid(emptyUser, "The user is not valid.");
        ResponseAssert.IsInvalid(emptyActor, "The administrator is not valid.");
    }

    /// <summary>Provides SetAdministratorAsync RemovingYourOwnRights IsAConflict behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_RemovingYourOwnRights_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddUser(dbContext, admin);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = admin.Id, ActorId = admin.Id, IsAdministrator = false });

        ResponseAssert.IsConflict(response, AdminUserMessages.CannotRemoveOwnAdminRights);
        userManager.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Never);
        userManager.Verify(x => x.RemoveFromRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    /// <summary>Provides SetAdministratorAsync UnknownUser ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_UnknownUser_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        userManager.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync((ApplicationUser?)null);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = Guid.NewGuid(), ActorId = admin.Id, IsAdministrator = true });

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
        userManager.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Once);
    }

    /// <summary>Provides SetAdministratorAsync AlreadyAnAdministrator SucceedsWithoutChanges behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_AlreadyAnAdministrator_SucceedsWithoutChanges()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser());
        userManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManager.Setup(x => x.IsInRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(true);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = admin.Id, IsAdministrator = true });

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        userManager.Verify(x => x.FindByIdAsync(user.Id.ToString()), Times.Once);
        userManager.Verify(x => x.IsInRoleAsync(user, RoleNames.Administrator), Times.Once);
        userManager.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        userManager.Verify(x => x.RemoveFromRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    /// <summary>Provides SetAdministratorAsync AlreadyARegularUser SucceedsWithoutChanges behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_AlreadyARegularUser_SucceedsWithoutChanges()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser());
        userManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManager.Setup(x => x.IsInRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(false);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = admin.Id, IsAdministrator = false });

        ResponseAssert.IsSuccess(response);
        userManager.Verify(x => x.FindByIdAsync(user.Id.ToString()), Times.Once);
        userManager.Verify(x => x.IsInRoleAsync(user, RoleNames.Administrator), Times.Once);
        userManager.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        userManager.Verify(x => x.RemoveFromRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    /// <summary>Provides SetAdministratorAsync GrantingTheRole AddsTheUserToTheAdministratorRole behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_GrantingTheRole_AddsTheUserToTheAdministratorRole()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser());
        userManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManager.Setup(x => x.IsInRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(false);
        userManager.Setup(x => x.AddToRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = admin.Id, IsAdministrator = true });

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        userManager.Verify(x => x.FindByIdAsync(user.Id.ToString()), Times.Once);
        userManager.Verify(x => x.IsInRoleAsync(user, RoleNames.Administrator), Times.Once);
        userManager.Verify(x => x.AddToRoleAsync(user, RoleNames.Administrator), Times.Once);
    }

    /// <summary>Provides SetAdministratorAsync GrantingTheRoleToYourself IsAllowed behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_GrantingTheRoleToYourself_IsAllowed()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        AddUser(dbContext, admin);
        userManager.Setup(x => x.FindByIdAsync(admin.Id.ToString())).ReturnsAsync(admin);
        userManager.Setup(x => x.IsInRoleAsync(admin, RoleNames.Administrator)).ReturnsAsync(false);
        userManager.Setup(x => x.AddToRoleAsync(admin, RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = admin.Id, ActorId = admin.Id, IsAdministrator = true });

        ResponseAssert.IsSuccess(response);
        userManager.Verify(x => x.FindByIdAsync(admin.Id.ToString()), Times.Once);
        userManager.Verify(x => x.IsInRoleAsync(admin, RoleNames.Administrator), Times.Once);
        userManager.Verify(x => x.AddToRoleAsync(admin, RoleNames.Administrator), Times.Once);
    }

    /// <summary>Provides SetAdministratorAsync RevokingTheRole RemovesTheUserFromTheAdministratorRole behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_RevokingTheRole_RemovesTheUserFromTheAdministratorRole()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser());
        userManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManager.Setup(x => x.IsInRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(true);
        userManager.Setup(x => x.RemoveFromRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = admin.Id, IsAdministrator = false });

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(user.Id, response.ResponseData);
        userManager.Verify(x => x.FindByIdAsync(user.Id.ToString()), Times.Once);
        userManager.Verify(x => x.IsInRoleAsync(user, RoleNames.Administrator), Times.Once);
        userManager.Verify(x => x.RemoveFromRoleAsync(user, RoleNames.Administrator), Times.Once);
    }

    /// <summary>Provides SetAdministratorAsync WhenTheRoleChangeFails ReturnsAConflictWithTheErrors behavior.</summary>
    [TestMethod]
    public async Task SetAdministratorAsync_WhenTheRoleChangeFails_ReturnsAConflictWithTheErrors()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminUserService) = await CreateServicesAsync(scope.ServiceProvider);
        var user = AddUser(dbContext, TestData.NewUser());
        userManager.Setup(x => x.FindByIdAsync(user.Id.ToString())).ReturnsAsync(user);
        userManager.Setup(x => x.IsInRoleAsync(user, RoleNames.Administrator)).ReturnsAsync(false);
        userManager.Setup(x => x.AddToRoleAsync(user, RoleNames.Administrator))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "The role store is unavailable." }));

        var response = await adminUserService.SetAdministratorAsync(
            new AdminUserRoleRequestData { UserId = user.Id, ActorId = admin.Id, IsAdministrator = true });

        ResponseAssert.IsConflict(response, "The role store is unavailable.");
        userManager.Verify(x => x.FindByIdAsync(user.Id.ToString()), Times.Once);
        userManager.Verify(x => x.IsInRoleAsync(user, RoleNames.Administrator), Times.Once);
        userManager.Verify(x => x.AddToRoleAsync(user, RoleNames.Administrator), Times.Once);
    }
}
