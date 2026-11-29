using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Web.ApiControllers;
using PlayOn.Web.Controllers;

namespace PlayOn.Web.Tests.Controllers;

/// <summary>
/// Guards the access rules that are expressed purely through attributes.
/// </summary>
[TestClass]
public class ControllerSecurityTests
{
    /// <summary>
    /// Verifies that public actions on <see cref="HomeController"/> allow anonymous access and are restricted to HTTP GET.
    /// </summary>
    [TestMethod]
    public void HomeController_PublicActions_AreAnonymous()
    {
        foreach (var name in new[] { nameof(HomeController.Index), nameof(HomeController.Privacy) })
        {
            var method = typeof(HomeController).GetMethod(name)!;

            Assert.IsTrue(method.IsDefined(typeof(AllowAnonymousAttribute), false), $"{name} must be anonymous.");
            Assert.IsTrue(method.IsDefined(typeof(HttpGetAttribute), false), $"{name} must be GET.");
        }
    }

    /// <summary>
    /// Verifies that <see cref="VenuesController"/> permits anonymous access at the class level.
    /// </summary>
    [TestMethod]
    public void VenuesController_IsAnonymous()
        => Assert.IsTrue(typeof(VenuesController).IsDefined(typeof(AllowAnonymousAttribute), false));

    /// <summary>
    /// Verifies that authenticated user controllers inherit from <see cref="BaseController"/> and do not opt out of authorization with <see cref="AllowAnonymousAttribute"/>.
    /// </summary>
    /// <param name="controllerType">The controller type under test.</param>
    [TestMethod]
    [DataRow(typeof(NotificationsController))]
    [DataRow(typeof(RatingsController))]
    [DataRow(typeof(PlayersController))]
    [DataRow(typeof(ParticipationController))]
    [DataRow(typeof(MatchesController))]
    public void UserControllers_InheritAuthorizationFromBaseController(Type controllerType)
    {
        Assert.IsTrue(typeof(BaseController).IsAssignableFrom(controllerType));
        Assert.IsFalse(controllerType.IsDefined(typeof(AllowAnonymousAttribute), false),
            $"{controllerType.Name} must not be anonymous at class level.");
    }

    /// <summary>
    /// Verifies that <see cref="NotificationsApiController"/> requires authorization, behaves as an API controller, and uses the <c>api/notifications</c> route template.
    /// </summary>
    [TestMethod]
    public void NotificationsApiController_IsAuthorizedApiControllerOnExpectedRoute()
    {
        var type = typeof(NotificationsApiController);

        Assert.IsTrue(type.IsDefined(typeof(AuthorizeAttribute), false));
        Assert.IsTrue(type.IsDefined(typeof(ApiControllerAttribute), false));
        Assert.AreEqual("api/notifications", type.GetCustomAttribute<RouteAttribute>()!.Template);
    }

    /// <summary>
    /// Verifies that state-changing notification actions use HTTP POST and enforce anti-forgery token validation.
    /// </summary>
    /// <param name="controllerType">The controller declaring the action.</param>
    /// <param name="action">The name of the action method under test.</param>
    [TestMethod]
    [DataRow(typeof(NotificationsController), nameof(NotificationsController.Read))]
    [DataRow(typeof(NotificationsController), nameof(NotificationsController.ReadAll))]
    public void StateChangingNotificationActions_ArePostWithAntiForgery(Type controllerType, string action)
    {
        var method = controllerType.GetMethod(action)!;

        Assert.IsTrue(method.IsDefined(typeof(HttpPostAttribute), false));
        Assert.IsTrue(method.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), false));
    }

    /// <summary>
    /// Verifies that all declared HTTP POST actions on <see cref="PlayersController"/> and <see cref="RatingsController"/> include <see cref="ValidateAntiForgeryTokenAttribute"/>.
    /// </summary>
    [TestMethod]
    public void PostActions_OnPlayersAndRatings_HaveAntiForgery()
    {
        var postMethods = new[] { typeof(PlayersController), typeof(RatingsController) }
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.IsDefined(typeof(HttpPostAttribute), false))
            .ToList();

        Assert.IsTrue(postMethods.Count > 0);
        foreach (var method in postMethods)
        {
            Assert.IsTrue(method.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), false),
                $"{method.DeclaringType!.Name}.{method.Name} is missing [ValidateAntiForgeryToken].");
        }
    }
}