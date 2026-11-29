using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using PlayOn.Web.Controllers;
using PlayOn.Web.ViewModels.Error;

namespace PlayOn.Web.Tests.Controllers;

/// <summary>
/// Unit tests for <see cref="ErrorController"/> verifying error view selection, response status codes, model metadata, anonymous access, and cache headers.
/// </summary>
[TestClass]
public class ErrorControllerTests
{
    /// <summary>
    /// Controller instance under test.
    /// </summary>
    private ErrorController controller = null!;

    /// <summary>
    /// Initializes a fresh <see cref="ErrorController"/> with a default <see cref="HttpContext"/> before each test.
    /// </summary>
    [TestInitialize]
    public void Setup()
    {
        controller = new ErrorController
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
    }

    /// <summary>
    /// Extracts the <see cref="ErrorViewModel"/> from a <see cref="ViewResult"/> action result.
    /// </summary>
    /// <param name="result">The action result returned by an error action.</param>
    /// <returns>The strongly typed <see cref="ErrorViewModel"/> instance.</returns>
    private static ErrorViewModel ModelOf(IActionResult result)
    {
        var view = (ViewResult)result;
        return (ErrorViewModel)view.Model!;
    }

    /// <summary>
    /// Verifies that <see cref="ErrorController.Index(int)"/> returns the 404 view, sets status code 404, and populates the error model.
    /// </summary>
    [TestMethod]
    public void Index_404_ReturnsNotFoundViewAndSetsStatusCode()
    {
        var result = controller.Index(StatusCodes.Status404NotFound);

        var view = (ViewResult)result;
        Assert.AreEqual("NotFoundError404", view.ViewName);
        Assert.AreEqual(404, ModelOf(result).Code);
        Assert.AreEqual(404, controller.Response.StatusCode);
    }

    /// <summary>
    /// Verifies that <see cref="ErrorController.Index(int)"/> returns the 500 view, sets status code 500, and populates the error model.
    /// </summary>
    [TestMethod]
    public void Index_500_ReturnsInternalErrorViewAndSetsStatusCode()
    {
        var result = controller.Index(StatusCodes.Status500InternalServerError);

        var view = (ViewResult)result;
        Assert.AreEqual("InternalError500", view.ViewName);
        Assert.AreEqual(500, ModelOf(result).Code);
        Assert.AreEqual(500, controller.Response.StatusCode);
    }

    /// <summary>
    /// Verifies that non-404 and non-500 status codes render the generic error view while preserving the requested status code.
    /// </summary>
    /// <param name="statusCode">The HTTP status code passed to <see cref="ErrorController.Index(int)"/>.</param>
    [TestMethod]
    [DataRow(400)]
    [DataRow(401)]
    [DataRow(403)]
    [DataRow(418)]
    [DataRow(503)]
    public void Index_OtherStatusCode_ReturnsGenericErrorViewWithThatCode(int statusCode)
    {
        var result = controller.Index(statusCode);

        var view = (ViewResult)result;
        Assert.AreEqual("Error", view.ViewName);
        Assert.AreEqual(statusCode, ModelOf(result).Code);
        Assert.AreEqual(statusCode, controller.Response.StatusCode);
        Assert.AreEqual("Error", ModelOf(result).Title);
    }

    /// <summary>
    /// Verifies that <see cref="ErrorController.Index(int)"/> defaults to status code 500 when no code is supplied.
    /// </summary>
    [TestMethod]
    public void Index_DefaultParameter_Is500()
    {
        var result = controller.Index();

        Assert.AreEqual("InternalError500", ((ViewResult)result).ViewName);
        Assert.AreEqual(500, controller.Response.StatusCode);
    }

    /// <summary>
    /// Verifies that <see cref="ErrorController.Default"/> returns the internal error view with status code 500.
    /// </summary>
    [TestMethod]
    public void Default_ReturnsInternalErrorView()
    {
        var result = controller.Default();

        Assert.AreEqual("InternalError500", ((ViewResult)result).ViewName);
        Assert.AreEqual(500, ModelOf(result).Code);
        Assert.AreEqual(500, controller.Response.StatusCode);
    }

    /// <summary>
    /// Verifies that error view models include non-empty title and message text across representative status codes.
    /// </summary>
    [TestMethod]
    public void ErrorModels_HaveTitleAndMessage()
    {
        foreach (var code in new[] { 404, 500, 418 })
        {
            var model = ModelOf(controller.Index(code));

            Assert.IsFalse(string.IsNullOrWhiteSpace(model.Title));
            Assert.IsFalse(string.IsNullOrWhiteSpace(model.Message));
        }
    }

    /// <summary>
    /// Verifies that <see cref="ErrorController"/> allows anonymous access.
    /// </summary>
    [TestMethod]
    public void ErrorController_IsAnonymous()
        => Assert.AreEqual(1, typeof(ErrorController).GetCustomAttributes(typeof(AllowAnonymousAttribute), false).Length);

    /// <summary>
    /// Verifies that error actions configure <see cref="ResponseCacheAttribute"/> with <c>NoStore</c> enabled and caching disabled.
    /// </summary>
    /// <param name="actionName">The name of the error controller action method under test.</param>
    [TestMethod]
    [DataRow(nameof(ErrorController.Index))]
    [DataRow(nameof(ErrorController.Default))]
    public void ErrorActions_AreNeverCached(string actionName)
    {
        var method = typeof(ErrorController).GetMethod(actionName)!;

        var cache = (ResponseCacheAttribute)method.GetCustomAttributes(typeof(ResponseCacheAttribute), false).Single();

        Assert.IsTrue(cache.NoStore);
        Assert.AreEqual(0, cache.Duration);
        Assert.AreEqual(ResponseCacheLocation.None, cache.Location);
    }
}