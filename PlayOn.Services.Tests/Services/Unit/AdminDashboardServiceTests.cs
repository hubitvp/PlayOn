using Moq;
using PlayOn.Services.Tests.Substitutes;
using DataModels = PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class AdminDashboardServiceTests
{
    [TestMethod]
    public async Task GetDashboardAsync_WhenRepositoriesAreEmpty_ReturnsSuccessfulEmptyDashboard()
    {
        var users = new RepositoryMock<DataModels.ApplicationUser>();
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var venues = new RepositoryMock<DataModels.Venue>();
        var ratings = new RepositoryMock<DataModels.PlayerRating>();
        var service = new AdminDashboardService(
            users.Mock.Object, matches.Mock.Object, sports.Mock.Object,
            venues.Mock.Object, ratings.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 12, 4, 10, 0, 0)));

        var result = await service.GetDashboardAsync();

        Assert.IsTrue(result.IsSuccess);
        users.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.AtLeastOnce);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.AtLeastOnce);
    }
}
