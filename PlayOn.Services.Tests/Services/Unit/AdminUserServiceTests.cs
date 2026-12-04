using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Moq;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminUsers.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class AdminUserServiceTests
{
    [TestMethod]
    public async Task SetActiveAsync_WhenAdministratorTriesToDeactivateSelf_ReturnsConflict()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var userStore = new Mock<IUserStore<ApplicationUser>>();
        var userManager = new UserManager<ApplicationUser>(
            userStore.Object,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            Mock.Of<ILogger<UserManager<ApplicationUser>>>());
        var service = new AdminUserService(
            users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, userManager);
        var actorId = Guid.NewGuid();

        var result = await service.SetActiveAsync(new AdminUserStatusRequestData
        {
            UserId = actorId,
            ActorId = actorId,
            IsActive = false
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        users.Mock.Verify(x => x.FindAsync(It.IsAny<object[]>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenAdministratorTriesToRemoveOwnRights_ReturnsConflict()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var manager = CreateUserManager();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager);
        var actorId = Guid.NewGuid();

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData
        {
            UserId = actorId,
            ActorId = actorId,
            IsAdministrator = false
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        users.Mock.Verify(x => x.FindAsync(It.IsAny<object[]>()), Times.Never);
    }

    [TestMethod]
    public async Task GetUsersAsync_WhenRepositoryReturnsMatchingUsers_ReturnsFilteredUsersAndAdministratorFlags()
    {
        var administrator = ModelFactory.CreateUser(41, "Alex Morgan", "Sofia");
        var inactiveUser = ModelFactory.CreateUser(42, "Alex Inactive", "Sofia", isActive: false);
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(administrator, inactiveUser);

        var administratorRole = new ApplicationRole(PlayOn.Common.ApplicationConstants.RoleNames.Administrator)
        {
            Id = ModelFactory.Id(43)
        };
        var roles = new RepositoryMock<ApplicationRole>();
        roles.Returns(administratorRole);

        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        userRoles.Returns(new IdentityUserRole<Guid>
        {
            UserId = administrator.Id,
            RoleId = administratorRole.Id
        });

        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.GetUsersAsync(
            new AdminUserQueryRequestData
            {
                Search = "Alex",
                Status = PlayOn.Common.Enums.UserStatusFilter.Active
            },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(1, result.ResponseData.PageInfo.TotalItemsCount);
        var item = result.ResponseData.PageItems.Single();
        Assert.AreEqual(administrator.Id, item.Id);
        Assert.IsTrue(item.IsAdministrator);
        Assert.IsTrue(item.IsActive);
    }

    [TestMethod]
    public async Task SetActiveAsync_WhenRepositoryReturnsInactiveUser_ActivatesAndSavesUser()
    {
        var target = ModelFactory.CreateUser(44, isActive: false);
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(target);
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.SetActiveAsync(new AdminUserStatusRequestData
        {
            UserId = target.Id,
            ActorId = ModelFactory.Id(45),
            IsActive = true
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(target.Id, result.ResponseData);
        Assert.IsTrue(target.IsActive);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestMethod]
    public async Task SetActiveAsync_WhenDeactivatingUser_SavesAndRefreshesSecurityStamp()
    {
        var target = ModelFactory.CreateUser(46);
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(target);
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var manager = CreateMockUserManager();
        manager.Setup(x => x.UpdateSecurityStampAsync(target)).ReturnsAsync(IdentityResult.Success);
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetActiveAsync(new AdminUserStatusRequestData
        {
            UserId = target.Id,
            ActorId = ModelFactory.Id(47),
            IsActive = false
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.IsFalse(target.IsActive);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        manager.Verify(x => x.UpdateSecurityStampAsync(target), Times.Once);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenUserIsNotAdministrator_AddsAdministratorRole()
    {
        var target = ModelFactory.CreateUser(48);
        var manager = CreateMockUserManager();
        manager.Setup(x => x.FindByIdAsync(target.Id.ToString())).ReturnsAsync(target);
        manager.Setup(x => x.IsInRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator)).ReturnsAsync(false);
        manager.Setup(x => x.AddToRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData
        {
            UserId = target.Id,
            ActorId = ModelFactory.Id(49),
            IsAdministrator = true
        });

        Assert.IsTrue(result.IsSuccess);
        manager.Verify(x => x.AddToRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator), Times.Once);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenUserIsAdministrator_RemovesAdministratorRole()
    {
        var target = ModelFactory.CreateUser(55);
        var manager = CreateMockUserManager();
        manager.Setup(x => x.FindByIdAsync(target.Id.ToString())).ReturnsAsync(target);
        manager.Setup(x => x.IsInRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator)).ReturnsAsync(true);
        manager.Setup(x => x.RemoveFromRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator)).ReturnsAsync(IdentityResult.Success);
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData
        {
            UserId = target.Id,
            ActorId = ModelFactory.Id(56),
            IsAdministrator = false
        });

        Assert.IsTrue(result.IsSuccess);
        manager.Verify(x => x.RemoveFromRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator), Times.Once);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenUserDoesNotExist_ReturnsNotFound()
    {
        var manager = CreateMockUserManager();
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData
        {
            UserId = ModelFactory.Id(57),
            ActorId = ModelFactory.Id(58),
            IsAdministrator = true
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        manager.Verify(x => x.IsInRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenRequestedRoleAlreadyMatches_DoesNotChangeRole()
    {
        var target = ModelFactory.CreateUser(50);
        var manager = CreateMockUserManager();
        manager.Setup(x => x.FindByIdAsync(target.Id.ToString())).ReturnsAsync(target);
        manager.Setup(x => x.IsInRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator)).ReturnsAsync(true);
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData
        {
            UserId = target.Id,
            ActorId = ModelFactory.Id(51),
            IsAdministrator = true
        });

        Assert.IsTrue(result.IsSuccess);
        manager.Verify(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
        manager.Verify(x => x.RemoveFromRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenRoleChangeFails_ReturnsConflictWithIdentityErrors()
    {
        var target = ModelFactory.CreateUser(52);
        var manager = CreateMockUserManager();
        manager.Setup(x => x.FindByIdAsync(target.Id.ToString())).ReturnsAsync(target);
        manager.Setup(x => x.IsInRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator)).ReturnsAsync(false);
        manager.Setup(x => x.AddToRoleAsync(target, PlayOn.Common.ApplicationConstants.RoleNames.Administrator))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Role assignment failed" }));
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData
        {
            UserId = target.Id,
            ActorId = ModelFactory.Id(53),
            IsAdministrator = true
        });

        Assert.AreEqual(ServiceStatus.Conflict, result.Status);
        Assert.AreEqual("Role assignment failed", result.Errors.Single().ErrorMessage);
    }

    [TestMethod]
    public async Task GetUsersAsync_WhenAdministratorRoleIsMissing_LeavesUsersUnflagged()
    {
        var target = ModelFactory.CreateUser(54, "Jordan Lee");
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(target);
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(target.Id, result.ResponseData.PageItems.Single().Id);
        Assert.IsFalse(result.ResponseData.PageItems.Single().IsAdministrator);
        userRoles.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetUsersAsync_WhenRepositoryReturnsNoUsers_ReturnsEmptyPage()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.GetUsersAsync(new AdminUserQueryRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
        roles.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetUsersAsync_WhenSearchExceedsLimit_ReturnsValidationFailureWithoutQuerying()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.GetUsersAsync(
            new AdminUserQueryRequestData { Search = new string('x', 61) },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetUsersAsync_WhenFilteringInactiveUsers_ReturnsOnlyInactiveMatches()
    {
        var inactive = ModelFactory.CreateUser(59, "Inactive Player", isActive: false);
        var active = ModelFactory.CreateUser(60, "Active Player");
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(inactive, active);
        var roles = new RepositoryMock<ApplicationRole>();
        roles.Returns(new ApplicationRole(PlayOn.Common.ApplicationConstants.RoleNames.Administrator)
        {
            Id = ModelFactory.Id(61)
        });
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.GetUsersAsync(
            new AdminUserQueryRequestData { Status = PlayOn.Common.Enums.UserStatusFilter.Inactive },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(inactive.Id, result.ResponseData.PageItems.Single().Id);
        Assert.IsFalse(result.ResponseData.PageItems.Single().IsActive);
    }

    [TestMethod]
    public async Task SetActiveAsync_WhenUserDoesNotExist_ReturnsNotFound()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.SetActiveAsync(new AdminUserStatusRequestData
        {
            UserId = ModelFactory.Id(62),
            ActorId = ModelFactory.Id(63),
            IsActive = true
        });

        Assert.AreEqual(ServiceStatus.NotFound, result.Status);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SetActiveAsync_WhenUserAlreadyHasRequestedStatus_DoesNotSave()
    {
        var user = ModelFactory.CreateUser(64);
        var users = new RepositoryMock<ApplicationUser>();
        users.Returns(user);
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.SetActiveAsync(new AdminUserStatusRequestData
        {
            UserId = user.Id,
            ActorId = ModelFactory.Id(65),
            IsActive = true
        });

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(user.Id, result.ResponseData);
        users.Mock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [TestMethod]
    public async Task SetAdministratorAsync_WhenRequestIsInvalid_ReturnsValidationFailureWithoutCallingUserManager()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var manager = CreateMockUserManager();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, manager.Object);

        var result = await service.SetAdministratorAsync(new AdminUserRoleRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        manager.Verify(x => x.FindByIdAsync(It.IsAny<string>()), Times.Never);
    }

    [TestMethod]
    public async Task SetActiveAsync_WhenRequestHasEmptyUserId_ReturnsValidationFailureWithoutQuerying()
    {
        var users = new RepositoryMock<ApplicationUser>();
        var roles = new RepositoryMock<ApplicationRole>();
        var userRoles = new RepositoryMock<IdentityUserRole<Guid>>();
        var service = new AdminUserService(users.Mock.Object, roles.Mock.Object, userRoles.Mock.Object, CreateUserManager());

        var result = await service.SetActiveAsync(new AdminUserStatusRequestData
        {
            ActorId = ModelFactory.Id(66),
            IsActive = true
        });

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    private static UserManager<ApplicationUser> CreateUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new UserManager<ApplicationUser>(store.Object, Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(), Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(), new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), null!, Mock.Of<ILogger<UserManager<ApplicationUser>>>());
    }

    private static Mock<UserManager<ApplicationUser>> CreateMockUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(
            store.Object,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            Mock.Of<ILogger<UserManager<ApplicationUser>>>());
    }

}
