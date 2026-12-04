using Moq;
using PlayOn.Data.Models;
using PlayOn.Services.Data;
using PlayOn.Services.Tests.Substitutes;
using System.ComponentModel.DataAnnotations;

namespace PlayOn.Services.Tests.Services.Unit;

[TestClass]
public sealed class VenueServiceTests
{
    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryIsEmpty_ReturnsSuccessfulEmptyPage()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new VenueService(repository.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 12, 4, 10, 0, 0)));

        var result = await service.GetSinglePageAsync(new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(0, result.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRequestValidationFails_ReturnsFailureWithoutQueryingRepository()
    {
        var repository = new RepositoryMock<Venue>();
        var service = new VenueService(repository.Mock.Object,
            new TestTimeProvider(new DateTime(2026, 12, 4, 10, 0, 0)));

        var result = await service.GetSinglePageAsync(new InvalidPageRequestData());

        Assert.AreEqual(ServiceStatus.InvalidInput, result.Status);
        Assert.AreEqual("Invalid page request.", result.Errors.Single().ErrorMessage);
        repository.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSinglePageAsync_WhenRepositoryReturnsBookedUpcomingVenue_MapsVenueAndMatch()
    {
        var match = ModelFactory.CreateMatch(91, PlayOn.Common.Enums.MatchStatus.Confirmed);
        match.Event!.Venue.Date = ModelFactory.SampleDate;
        var venue = match.Event.Venue;
        var repository = new RepositoryMock<Venue>();
        repository.Returns(venue);
        var service = new VenueService(repository.Mock.Object,
            new TestTimeProvider(ModelFactory.SampleNow));

        var result = await service.GetSinglePageAsync(new PageRequestData());

        Assert.IsTrue(result.IsSuccess);
        var item = result.ResponseData.PageItems.Single();
        Assert.AreEqual(venue.Id, item.Id);
        Assert.AreEqual(match.Id, item.MatchId);
        Assert.AreEqual(match.Title, item.MatchTitle);
        Assert.AreEqual(match.Event.Court.Name, item.Court.Name);
        Assert.AreEqual(1, result.ResponseData.PageInfo.TotalItemsCount);
    }

    private sealed class InvalidPageRequestData : PageRequestData, IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            yield return new ValidationResult("Invalid page request.");
        }
    }
}
