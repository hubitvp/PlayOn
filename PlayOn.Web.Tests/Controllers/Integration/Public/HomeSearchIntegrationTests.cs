using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Public;

[TestClass]
public sealed class HomeSearchIntegrationTests : IntegrationTestBase
{
    [TestMethod]
    public async Task Index_CityFilter_ReturnsMatchesFromSelectedCity()
    {
        await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync("/?city=Svishtov");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "Integration test football match");
    }

    [TestMethod]
    public async Task Index_UnknownCity_ReturnsEmptyResultsWithoutError()
    {
        await SeedMatchAsync(AdministratorUserId);

        var response = await AnonymousClient.GetAsync("/?city=CityThatDoesNotExist");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.IsFalse(html.Contains(
            "Integration test football match",
            StringComparison.Ordinal));
    }
}
