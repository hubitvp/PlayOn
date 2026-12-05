using Moq;
using PlayOn.Data.Models;

namespace PlayOn.Services.Tests;

[TestClass]
public class SportServiceTests
{
    private sealed class Fixture
    {
        public Fixture(params Sport[] sports)
        {
            Sports = new RepositoryMock<Sport>(sports);
            Sut = new SportService(Sports.Object);
        }

        public RepositoryMock<Sport> Sports { get; }

        public SportService Sut { get; }
    }

    [TestMethod]
    public async Task GetSportOptionsAsync_WithSports_ReturnsThemOrderedByName()
    {
        var tennis = TestData.NewSport("Tennis");
        var basketball = TestData.NewSport("Basketball");
        var football = TestData.NewSport("Football");
        var f = new Fixture(tennis, basketball, football);

        var response = await f.Sut.GetSportOptionsAsync();

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(
            new[] { "Basketball", "Football", "Tennis" },
            response.ResponseData.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetSportOptionsAsync_MapsIdAndName()
    {
        var sport = TestData.NewSport("Padel");
        var f = new Fixture(sport);

        var response = await f.Sut.GetSportOptionsAsync();

        var item = response.ResponseData.Single();
        Assert.AreEqual(sport.Id, item.Id);
        Assert.AreEqual("Padel", item.Name);
    }

    [TestMethod]
    public async Task GetSportOptionsAsync_WithNoSports_ReturnsSuccessWithEmptyList()
    {
        var f = new Fixture();

        var response = await f.Sut.GetSportOptionsAsync();

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(0, response.ResponseData.Count);
    }

    [TestMethod]
    public async Task GetSportOptionsAsync_OnlyReadsFromTheRepository()
    {
        var f = new Fixture(TestData.NewSport());

        await f.Sut.GetSportOptionsAsync();

        f.Sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
        Assert.AreEqual(0, f.Sports.SaveCount);
        Assert.AreEqual(0, f.Sports.Added.Count);
    }
}
