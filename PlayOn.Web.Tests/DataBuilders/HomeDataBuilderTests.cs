using System.Globalization;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.ViewModels.Home;

namespace PlayOn.Web.Tests.DataBuilders;

/// <summary>
/// Unit tests for <see cref="HomeDataBuilder"/> verifying home search filter mapping and invariant date parsing.
/// </summary>
[TestClass]
public class HomeDataBuilderTests
{
    /// <summary>
    /// Builder instance under test initialized with a <see cref="DisplayFormatter"/>.
    /// </summary>
    private readonly HomeDataBuilder builder = new(new DisplayFormatter());

    /// <summary>
    /// Verifies that <see cref="HomeDataBuilder.HomeSearchToRequestData(HomeViewModel)"/> maps sport, city, and valid start date values into request data.
    /// </summary>
    [TestMethod]
    public void HomeSearchToRequestData_CopiesFiltersAndParsesDate()
    {
        var sportId = Guid.NewGuid();
        var model = new HomeViewModel { SportId = sportId, City = "Sofia", From = "2026-11-11" };

        var result = builder.HomeSearchToRequestData(model);

        Assert.AreEqual(sportId, result.SportId);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(new DateOnly(2026, 11, 11), result.From);
    }

    /// <summary>
    /// Verifies that blank, malformed, or out-of-range date strings result in a <see langword="null"/> <c>From</c> value.
    /// </summary>
    /// <param name="from">The invalid or whitespace date string under test.</param>
    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("garbage")]
    [DataRow("2026-13-45")]
    public void HomeSearchToRequestData_InvalidDate_YieldsNullFrom(string from)
    {
        var result = builder.HomeSearchToRequestData(new HomeViewModel { From = from });

        Assert.IsNull(result.From);
    }

    /// <summary>
    /// Verifies that a <see langword="null"/> <c>From</c> date string results in a <see langword="null"/> parsed date.
    /// </summary>
    [TestMethod]
    public void HomeSearchToRequestData_NullDate_YieldsNullFrom()
    {
        var result = builder.HomeSearchToRequestData(new HomeViewModel { From = null });

        Assert.IsNull(result.From);
    }

    /// <summary>
    /// Verifies that <see cref="HomeDataBuilder.HomeSearchToRequestData(HomeViewModel)"/> parses dates using <see cref="CultureInfo.InvariantCulture"/> even when <see cref="CultureInfo.CurrentCulture"/> is changed.
    /// </summary>
    [TestMethod]
    public void HomeSearchToRequestData_ParsesDateWithInvariantCulture_RegardlessOfCurrentCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("bg-BG");

            var result = builder.HomeSearchToRequestData(new HomeViewModel { From = "11/25/2026" });

            Assert.AreEqual(new DateOnly(2026, 11, 25), result.From);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}