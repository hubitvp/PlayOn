using PlayOn.Data.Models;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class SportServiceTests
{
    [TestMethod]
    public async Task GetSportOptionsAsync_WhenRepositoryIsEmpty_ReturnsEmptyOptions()
    {
        var repository = new RepositoryMock<Sport>();
        var service = new SportService(repository.Mock.Object);

        var result = await service.GetSportOptionsAsync();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.Count);
    }

    [TestMethod]
    public async Task GetSportOptionsAsync_WhenRepositoryReturnsSports_OrdersAndMapsThemByName()
    {
        var zulu = ModelFactory.CreateSport(101, name: "Zulu");
        var alpha = ModelFactory.CreateSport(102, name: "Alpha");
        var repository = new RepositoryMock<Sport>();
        repository.Returns(zulu, alpha);
        var service = new SportService(repository.Mock.Object);

        var result = await service.GetSportOptionsAsync();

        Assert.IsTrue(result.IsSuccess);
        CollectionAssert.AreEqual(
            new[] { alpha.Id, zulu.Id },
            result.ResponseData.Select(x => x.Id).ToArray());
    }
}
