using Moq;
using PlayOn.Services.Data;
using PlayOn.Services.Data.Home.RequestData;
using PlayOn.Services.Data.Home.ResponseModels;
using PlayOn.Services.Tests.Substitutes;
using System.ComponentModel.DataAnnotations;
using DataModels = PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class HomeServiceTests
{
    [TestMethod]
    public async Task GetSportOptionsAsync_WhenRepositoryIsEmpty_ReturnsEmptyOptions()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var service = new HomeService(matches.Mock.Object, sports.Mock.Object, TimeProvider.System);

        var result = await service.GetSportOptionsAsync();

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.Count);
        sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoriesAreEmpty_ReturnsSuccessfulEmptyPage()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var service = new HomeService(matches.Mock.Object, sports.Mock.Object, TimeProvider.System);

        var result = await service.GetSinglePageAsync(new Data.Home.RequestData.HomeSearchRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenDerivedRequestValidationFails_ReturnsValidationFailureWithoutQueryingMatches()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var service = new HomeService(matches.Mock.Object, sports.Mock.Object, TimeProvider.System);

        var result = await service.GetSinglePageAsync(
            new InvalidHomeSearchRequestData(),
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Invalid home search request.", result.Errors.Single().ErrorMessage);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRepositoriesAreEmpty_ReturnsSuccessfulResponse()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var service = new HomeService(matches.Mock.Object, sports.Mock.Object, TimeProvider.System);

        var result = await service.GetMainResponseModelAsync(new Data.Home.RequestData.HomeSearchRequestData(), new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenSportOptionsFail_ReturnsTheirFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var service = new Mock<HomeService>(matches.Mock.Object, sports.Mock.Object, TimeProvider.System)
        {
            CallBase = true
        };
        var failure = ServiceResponse<IReadOnlyList<HomeSportOptionsResponseModel>>
            .Failure("Sport options unavailable.");
        service.Setup(x => x.GetSportOptionsAsync()).ReturnsAsync(failure);

        var result = await service.Object.GetMainResponseModelAsync(
            new Data.Home.RequestData.HomeSearchRequestData(),
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Sport options unavailable.", result.Errors.Single().ErrorMessage);
        service.Verify(x => x.GetSportOptionsAsync(), Times.Once);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Once);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenSportDoesNotExist_ReturnsValidationFailure()
    {
        var matches = new RepositoryMock<DataModels.Match>();
        var sports = new RepositoryMock<DataModels.Sport>();
        var service = new HomeService(matches.Mock.Object, sports.Mock.Object, TimeProvider.System);

        var result = await service.GetMainResponseModelAsync(
            new Data.Home.RequestData.HomeSearchRequestData { SportId = Guid.NewGuid() },
            new PageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        matches.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetMainResponseModelAsync_WhenRepositoriesReturnMatchingRows_ReturnsFilteredPageAndSportOptions()
    {
        var sport = ModelFactory.CreateSport(61, name: "Basketball");
        var match = ModelFactory.CreateMatch(62);
        match.Event!.Sport = sport;
        match.Event.SportId = sport.Id;
        match.Event.Venue.City = "Plovdiv";

        var matches = new RepositoryMock<DataModels.Match>();
        matches.Returns(match);
        var sports = new RepositoryMock<DataModels.Sport>();
        sports.Returns(sport);
        var service = new HomeService(matches.Mock.Object, sports.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetMainResponseModelAsync(
            new Data.Home.RequestData.HomeSearchRequestData
            {
                SportId = sport.Id,
                City = "Plovdiv"
            },
            new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        var card = result.ResponseData.Page.PageItems.Single();
        Assert.AreEqual(match.Id, card.Id);
        Assert.AreEqual("Plovdiv", card.City);
        Assert.AreEqual(sport.Id, result.ResponseData.SportOptions.Single().Id);
    }

    private sealed class InvalidHomeSearchRequestData : HomeSearchRequestData, IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            yield return new ValidationResult("Invalid home search request.");
        }
    }
}
