using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Data.Models;
using PlayOn.Web.Controllers;

namespace PlayOn.Web.Tests.Controllers;

/// <summary>
/// Unit tests for <see cref="BaseController"/> covering user identity lookup, role checks, model state error mapping, and authorization attributes.
/// </summary>
[TestClass]
public class BaseControllerTests
{
    /// <summary>
    /// Mocked <see cref="UserManager{TUser}"/> used to control user ID resolution in tests.
    /// </summary>
    private Mock<UserManager<ApplicationUser>> userManager = null!;

    /// <summary>
    /// Test controller instance exposing protected members of <see cref="BaseController"/>.
    /// </summary>
    private TestController controller = null!;

    /// <summary>
    /// Initializes the mocked user manager, test controller, and an anonymous HTTP context before each test.
    /// </summary>
    [TestInitialize]
    public void Setup()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        userManager = new Mock<UserManager<ApplicationUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);

        controller = new TestController(userManager.Object);
        SetUser(new ClaimsPrincipal(new ClaimsIdentity()));
    }

    /// <summary>
    /// Assigns a <see cref="ClaimsPrincipal"/> to the test controller's <see cref="ControllerContext"/>.
    /// </summary>
    /// <param name="principal">The claims principal representing the current user.</param>
    private void SetUser(ClaimsPrincipal principal)
    {
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };
    }

    /// <summary>
    /// Creates an authenticated <see cref="ClaimsPrincipal"/> assigned the specified role claims.
    /// </summary>
    /// <param name="roles">Role names to attach as <see cref="ClaimTypes.Role"/> claims.</param>
    /// <returns>An authenticated <see cref="ClaimsPrincipal"/> instance.</returns>
    private static ClaimsPrincipal AuthenticatedUser(params string[] roles)
    {
        var claims = roles.Select(r => new Claim(ClaimTypes.Role, r)).ToList();
        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "TestAuth"));
    }

    // ---------- GetUserId ----------

    /// <summary>
    /// Verifies that a valid GUID string returned by <see cref="UserManager{TUser}.GetUserId(ClaimsPrincipal)"/> is parsed and returned.
    /// </summary>
    [TestMethod]
    public void GetUserId_ValidGuid_ReturnsParsedGuid()
    {
        var id = Guid.NewGuid();
        userManager.Setup(m => m.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns(id.ToString());

        Assert.AreEqual(id, controller.CallGetUserId());
    }

    /// <summary>
    /// Verifies that a <see langword="null"/> user ID results in <see cref="Guid.Empty"/>.
    /// </summary>
    [TestMethod]
    public void GetUserId_NullId_ReturnsEmptyGuid()
    {
        userManager.Setup(m => m.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns((string?)null);

        Assert.AreEqual(Guid.Empty, controller.CallGetUserId());
    }

    /// <summary>
    /// Verifies that malformed or non-GUID user ID strings result in <see cref="Guid.Empty"/>.
    /// </summary>
    /// <param name="value">The invalid user ID string under test.</param>
    [TestMethod]
    [DataRow("")]
    [DataRow("not-a-guid")]
    [DataRow("12345")]
    public void GetUserId_InvalidId_ReturnsEmptyGuid(string value)
    {
        userManager.Setup(m => m.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns(value);

        Assert.AreEqual(Guid.Empty, controller.CallGetUserId());
    }

    // ---------- IsUserAuthenticated ----------

    /// <summary>
    /// Verifies that an anonymous user is not treated as authenticated.
    /// </summary>
    [TestMethod]
    public void IsUserAuthenticated_AnonymousUser_ReturnsFalse()
        => Assert.IsFalse(controller.CallIsUserAuthenticated());

    /// <summary>
    /// Verifies that an authenticated user identity returns <see langword="true"/>.
    /// </summary>
    [TestMethod]
    public void IsUserAuthenticated_AuthenticatedUser_ReturnsTrue()
    {
        SetUser(AuthenticatedUser());

        Assert.IsTrue(controller.CallIsUserAuthenticated());
    }

    // ---------- IsAdmin ----------

    /// <summary>
    /// Verifies that a user in the <see cref="RoleNames.Administrator"/> role is recognized as an administrator.
    /// </summary>
    [TestMethod]
    public void IsAdmin_UserInAdministratorRole_ReturnsTrue()
    {
        SetUser(AuthenticatedUser(RoleNames.Administrator));

        Assert.IsTrue(controller.CallIsAdmin());
    }

    /// <summary>
    /// Verifies that a user holding a non-administrator role is not recognized as an administrator.
    /// </summary>
    [TestMethod]
    public void IsAdmin_UserWithOtherRole_ReturnsFalse()
    {
        SetUser(AuthenticatedUser("SomeOtherRole"));

        Assert.IsFalse(controller.CallIsAdmin());
    }

    /// <summary>
    /// Verifies that an anonymous user is not recognized as an administrator.
    /// </summary>
    [TestMethod]
    public void IsAdmin_AnonymousUser_ReturnsFalse()
        => Assert.IsFalse(controller.CallIsAdmin());

    // ---------- AddServiceErrors ----------

    /// <summary>
    /// Verifies that each <see cref="ValidationResult"/> adds its error message to every listed member name in <c>ModelState</c>.
    /// </summary>
    [TestMethod]
    public void AddServiceErrors_AddsMessageForEachMember()
    {
        var errors = new[]
        {
            new ValidationResult("Name is taken.", new[] { "Name" }),
            new ValidationResult("Dates overlap.", new[] { "StartsAt", "EndsAt" }),
        };

        controller.CallAddServiceErrors(errors);

        Assert.AreEqual("Name is taken.", controller.ModelState["Name"]!.Errors.Single().ErrorMessage);
        Assert.AreEqual("Dates overlap.", controller.ModelState["StartsAt"]!.Errors.Single().ErrorMessage);
        Assert.AreEqual("Dates overlap.", controller.ModelState["EndsAt"]!.Errors.Single().ErrorMessage);
        Assert.IsFalse(controller.ModelState.IsValid);
    }

    /// <summary>
    /// Verifies that a <see cref="ValidationResult"/> with a <see langword="null"/> error message falls back to the default error message.
    /// </summary>
    [TestMethod]
    public void AddServiceErrors_NullMessage_UsesDefaultMessage()
    {
        controller.CallAddServiceErrors(new[] { new ValidationResult(null, new[] { "City" }) });

        Assert.AreEqual("Input data is not correct.", controller.ModelState["City"]!.Errors.Single().ErrorMessage);
    }

    /// <summary>
    /// Verifies that validation results without member names add no field errors to <c>ModelState</c>.
    /// </summary>
    [TestMethod]
    public void AddServiceErrors_NoMembers_AddsNothing()
    {
        controller.CallAddServiceErrors(new[] { new ValidationResult("Global problem.") });

        Assert.IsTrue(controller.ModelState.IsValid);
    }

    /// <summary>
    /// Verifies that an empty validation error collection leaves <c>ModelState</c> valid.
    /// </summary>
    [TestMethod]
    public void AddServiceErrors_EmptyCollection_LeavesModelStateValid()
    {
        controller.CallAddServiceErrors(Array.Empty<ValidationResult>());

        Assert.IsTrue(controller.ModelState.IsValid);
    }

    /// <summary>
    /// Verifies that multiple errors targeting the same member name are both preserved in <c>ModelState</c>.
    /// </summary>
    [TestMethod]
    public void AddServiceErrors_SameMemberTwice_KeepsBothErrors()
    {
        controller.CallAddServiceErrors(new[]
        {
            new ValidationResult("First.", new[] { "Title" }),
            new ValidationResult("Second.", new[] { "Title" }),
        });

        Assert.AreEqual(2, controller.ModelState["Title"]!.Errors.Count);
    }

    // ---------- attributes ----------

    /// <summary>
    /// Verifies that <see cref="BaseController"/> declares a single non-inherited <see cref="AuthorizeAttribute"/>.
    /// </summary>
    [TestMethod]
    public void BaseController_RequiresAuthorization()
    {
        var attribute = typeof(BaseController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: false);

        Assert.AreEqual(1, attribute.Length);
    }

    /// <summary>
    /// Concrete test controller exposing protected helper methods of <see cref="BaseController"/>.
    /// </summary>
    private sealed class TestController : BaseController
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestController"/> class.
        /// </summary>
        /// <param name="userManager">The user manager passed to <see cref="BaseController"/>.</param>
        public TestController(UserManager<ApplicationUser> userManager) : base(userManager) { }

        /// <summary>
        /// Invokes <see cref="BaseController.GetUserId"/>.
        /// </summary>
        /// <returns>The resolved user ID.</returns>
        public Guid CallGetUserId() => GetUserId();

        /// <summary>
        /// Invokes <see cref="BaseController.IsUserAuthenticated"/>.
        /// </summary>
        /// <returns><see langword="true"/> if authenticated; otherwise <see langword="false"/>.</returns>
        public bool CallIsUserAuthenticated() => IsUserAuthenticated();

        /// <summary>
        /// Invokes <see cref="BaseController.IsAdmin"/>.
        /// </summary>
        /// <returns><see langword="true"/> if the user is an administrator; otherwise <see langword="false"/>.</returns>
        public bool CallIsAdmin() => IsAdmin();

        /// <summary>
        /// Invokes <see cref="BaseController.AddServiceErrors(IEnumerable{ValidationResult})"/>.
        /// </summary>
        /// <param name="errors">Validation errors to add to model state.</param>
        public void CallAddServiceErrors(IEnumerable<ValidationResult> errors) => AddServiceErrors(errors);
    }
}