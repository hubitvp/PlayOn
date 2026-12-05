using PlayOn.Web.Tests.Substitutes;
using System.Net;

namespace PlayOn.Web.Tests.Controllers.Integration.Public;

[TestClass]
public sealed class PublicPagesTests : IntegrationTestBase
{
    [TestMethod]
    public async Task HomeIndex_AnonymousRequest_ReturnsSuccess()
    {
        var response = await AnonymousClient.GetAsync("/");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "Find a game");
    }

    [TestMethod]
    public async Task HomePrivacy_AnonymousRequest_ReturnsSuccess()
    {
        var response = await AnonymousClient.GetAsync("/Home/Privacy");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task MatchesIndex_AnonymousRequest_ReturnsSuccess()
    {
        var response = await AnonymousClient.GetAsync("/Matches");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task VenuesIndex_AnonymousRequest_ReturnsSuccess()
    {
        var response = await AnonymousClient.GetAsync("/Venues");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task UnknownRoute_ReturnsNotFoundPageAnd404Status()
    {
        var response = await AnonymousClient.GetAsync("/does-not-exist");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        StringAssert.Contains(
            await response.Content.ReadAsStringAsync(),
            "The play has moved");
    }

    [TestMethod]
    public async Task MissingStaticAsset_ReturnsBare404()
    {
        var response = await AnonymousClient.GetAsync("/css/does-not-exist.css");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }
}
