using Moq;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminSports.RequestData;

namespace PlayOn.Services.Tests;

[TestClass]
public class AdminSportServiceTests
{
    private sealed class Fixture
    {
        public Fixture(params Sport[] sports)
        {
            Sports = new RepositoryMock<Sport>(sports);
            Sut = new AdminSportService(Sports.Object);
        }

        public RepositoryMock<Sport> Sports { get; }

        public AdminSportService Sut { get; }
    }

    private static PageRequestData Page(int number = 1, int size = 10)
        => new() { PageNumber = number, PageSize = size };

    private static AdminSportCreateRequestData CreateRequest(string name = "Padel Tennis") => new()
    {
        Name = name,
        Icon = SportIcon.TrophyDefault,
        DefaultMinPlayers = MatchRules.PlayersMinLimit,
        DefaultMaxPlayers = MatchRules.PlayersMaxLimit
    };

    private static AdminSportUpdateRequestData UpdateRequest(Guid sportId, string name = "Padel Tennis") => new()
    {
        SportId = sportId,
        Name = name,
        Icon = SportIcon.TrophyDefault,
        DefaultMinPlayers = MatchRules.PlayersMinLimit,
        DefaultMaxPlayers = MatchRules.PlayersMaxLimit
    };

    // ---------- GetSportsAsync ----------

    [TestMethod]
    public async Task GetSportsAsync_NullQuery_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => f.Sut.GetSportsAsync(null!, Page()));
    }

    [TestMethod]
    public async Task GetSportsAsync_SearchTermTooLong_ReturnsInvalidInputWithoutQuerying()
    {
        var f = new Fixture(TestData.NewSport());
        var query = new AdminSportQueryRequestData { Search = new string('x', MatchRules.SearchTermMaxLength + 1) };

        var response = await f.Sut.GetSportsAsync(query, Page());

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.IsTrue(response.Errors.Any());
        f.Sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetSportsAsync_WithoutSearch_ReturnsAllSportsOrderedByName()
    {
        var f = new Fixture(
            TestData.NewSport("Tennis"),
            TestData.NewSport("Basketball"),
            TestData.NewSport("Football"));

        var response = await f.Sut.GetSportsAsync(new AdminSportQueryRequestData(), Page());

        ResponseAssert.Succeeded(response);
        CollectionAssert.AreEqual(
            new[] { "Basketball", "Football", "Tennis" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
    }

    [TestMethod]
    public async Task GetSportsAsync_MapsUsageCounts()
    {
        var sport = TestData.NewSport("Football", minPlayers: 6, maxPlayers: 14);
        sport.Courts.Add(new CourtSport());
        sport.Courts.Add(new CourtSport());
        sport.Events.Add(new Event());
        sport.Preferences.Add(new SportPreference());
        sport.Preferences.Add(new SportPreference());
        sport.Preferences.Add(new SportPreference());
        var f = new Fixture(sport);

        var response = await f.Sut.GetSportsAsync(new AdminSportQueryRequestData(), Page());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(sport.Id, item.Id);
        Assert.AreEqual("Football", item.Name);
        Assert.AreEqual(sport.Icon, item.Icon);
        Assert.AreEqual(6, item.DefaultMinPlayers);
        Assert.AreEqual(14, item.DefaultMaxPlayers);
        Assert.AreEqual(2, item.CourtsCount);
        Assert.AreEqual(1, item.MatchesCount);
        Assert.AreEqual(3, item.PreferencesCount);
    }

    [TestMethod]
    public async Task GetSportsAsync_SearchFiltersByNameAndTrimsTheTerm()
    {
        var f = new Fixture(
            TestData.NewSport("Football"),
            TestData.NewSport("Basketball"),
            TestData.NewSport("Tennis"));

        var response = await f.Sut.GetSportsAsync(
            new AdminSportQueryRequestData { Search = "  ball  " },
            Page());

        CollectionAssert.AreEqual(
            new[] { "Basketball", "Football" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
        Assert.AreEqual(2, response.ResponseData.PageInfo.TotalItemsCount);
    }

    [TestMethod]
    public async Task GetSportsAsync_WhitespaceSearch_IsTreatedAsNoFilter()
    {
        var f = new Fixture(TestData.NewSport("A sport"), TestData.NewSport("B sport"));

        var response = await f.Sut.GetSportsAsync(
            new AdminSportQueryRequestData { Search = "   " },
            Page());

        Assert.AreEqual(2, response.ResponseData.PageItems.Count);
    }

    [TestMethod]
    public async Task GetSportsAsync_SecondPage_ReturnsTheRemainingSports()
    {
        var sports = Enumerable.Range(1, 5)
            .Select(i => TestData.NewSport($"Sport {i}"))
            .ToArray();
        var f = new Fixture(sports);

        var response = await f.Sut.GetSportsAsync(new AdminSportQueryRequestData(), Page(number: 2, size: 3));

        CollectionAssert.AreEqual(
            new[] { "Sport 4", "Sport 5" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
        Assert.AreEqual(2, response.ResponseData.PageInfo.PageNumber);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------- GetForEditAsync ----------

    [TestMethod]
    public async Task GetForEditAsync_EmptyId_ReturnsNotFoundWithoutQuerying()
    {
        var f = new Fixture(TestData.NewSport());

        var response = await f.Sut.GetForEditAsync(Guid.Empty);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
        f.Sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task GetForEditAsync_UnknownSport_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewSport());

        var response = await f.Sut.GetForEditAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
    }

    [TestMethod]
    public async Task GetForEditAsync_ExistingSport_ReturnsItsEditModel()
    {
        var sport = TestData.NewSport("Squash", minPlayers: 2, maxPlayers: 4);
        var f = new Fixture(sport, TestData.NewSport("Other"));

        var response = await f.Sut.GetForEditAsync(sport.Id);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(sport.Id, response.ResponseData.Id);
        Assert.AreEqual("Squash", response.ResponseData.Name);
        Assert.AreEqual(sport.Icon, response.ResponseData.Icon);
        Assert.AreEqual(2, response.ResponseData.DefaultMinPlayers);
        Assert.AreEqual(4, response.ResponseData.DefaultMaxPlayers);
    }

    // ---------- CreateAsync ----------

    [TestMethod]
    public async Task CreateAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.CreateAsync(null!));
    }

    [TestMethod]
    public async Task CreateAsync_InvalidRequest_ReturnsInvalidInputAndSavesNothing()
    {
        var f = new Fixture();
        var request = CreateRequest();
        request.DefaultMinPlayers = MatchRules.PlayersMaxLimit;
        request.DefaultMaxPlayers = MatchRules.PlayersMinLimit;

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Sports.Added.Count);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_EmptyName_ReturnsInvalidInput()
    {
        var f = new Fixture();

        var response = await f.Sut.CreateAsync(CreateRequest(name: string.Empty));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_DuplicateName_ReturnsFailureOnTheNameMemberAndSavesNothing()
    {
        var f = new Fixture(TestData.NewSport("Padel Tennis"));

        var response = await f.Sut.CreateAsync(CreateRequest("  Padel Tennis  "));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(AdminSportMessages.DuplicateName, response);
        ResponseAssert.HasErrorOnMember(nameof(AdminSportCreateRequestData.Name), response);
        Assert.AreEqual(0, f.Sports.Added.Count);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task CreateAsync_ValidRequest_AddsTheSportWithTrimmedNameAndSavesOnce()
    {
        var f = new Fixture(TestData.NewSport("Football"));
        var request = CreateRequest("  Padel Tennis  ");

        var response = await f.Sut.CreateAsync(request);

        ResponseAssert.Succeeded(response);
        var added = f.Sports.Added.Single();
        Assert.AreEqual(response.ResponseData, added.Id);
        Assert.AreEqual("Padel Tennis", added.Name);
        Assert.AreEqual(request.Icon, added.Icon);
        Assert.AreEqual(request.DefaultMinPlayers, added.DefaultMinPlayers);
        Assert.AreEqual(request.DefaultMaxPlayers, added.DefaultMaxPlayers);
        Assert.AreEqual(1, f.Sports.SaveCount);
    }

    // ---------- UpdateAsync ----------

    [TestMethod]
    public async Task UpdateAsync_NullRequest_ThrowsArgumentNullException()
    {
        var f = new Fixture();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => f.Sut.UpdateAsync(null!));
    }

    [TestMethod]
    public async Task UpdateAsync_EmptySportId_ReturnsInvalidInput()
    {
        var f = new Fixture(TestData.NewSport());

        var response = await f.Sut.UpdateAsync(UpdateRequest(Guid.Empty));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_UnknownSport_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewSport());

        var response = await f.Sut.UpdateAsync(UpdateRequest(Guid.NewGuid()));

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_NameUsedByAnotherSport_ReturnsFailureAndDoesNotChangeTheSport()
    {
        var target = TestData.NewSport("Squash");
        var other = TestData.NewSport("Padel Tennis");
        var f = new Fixture(target, other);

        var response = await f.Sut.UpdateAsync(UpdateRequest(target.Id, "Padel Tennis"));

        ResponseAssert.HasStatus(ServiceStatus.InvalidInput, response);
        ResponseAssert.HasError(AdminSportMessages.DuplicateName, response);
        ResponseAssert.HasErrorOnMember(nameof(AdminSportUpdateRequestData.Name), response);
        Assert.AreEqual("Squash", target.Name);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_KeepingItsOwnName_IsAllowed()
    {
        var sport = TestData.NewSport("Padel Tennis", minPlayers: 2, maxPlayers: 4);
        var f = new Fixture(sport);

        var response = await f.Sut.UpdateAsync(UpdateRequest(sport.Id, "Padel Tennis"));

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(sport.Id, response.ResponseData);
        Assert.AreEqual(1, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task UpdateAsync_ValidRequest_AppliesTheChangesWithTrimmedNameAndSavesOnce()
    {
        var sport = TestData.NewSport("Squash", minPlayers: 2, maxPlayers: 2);
        var f = new Fixture(sport);
        var request = UpdateRequest(sport.Id, "  Padel Tennis  ");

        var response = await f.Sut.UpdateAsync(request);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual("Padel Tennis", sport.Name);
        Assert.AreEqual(request.DefaultMinPlayers, sport.DefaultMinPlayers);
        Assert.AreEqual(request.DefaultMaxPlayers, sport.DefaultMaxPlayers);
        Assert.AreEqual(1, f.Sports.SaveCount);
    }

    // ---------- DeleteAsync ----------

    [TestMethod]
    public async Task DeleteAsync_EmptyId_ReturnsNotFoundWithoutQuerying()
    {
        var f = new Fixture(TestData.NewSport());

        var response = await f.Sut.DeleteAsync(Guid.Empty);

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
        f.Sports.Mock.Verify(x => x.Query(It.IsAny<bool>()), Times.Never);
    }

    [TestMethod]
    public async Task DeleteAsync_UnknownSport_ReturnsNotFound()
    {
        var f = new Fixture(TestData.NewSport());

        var response = await f.Sut.DeleteAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(ServiceStatus.NotFound, response);
        Assert.AreEqual(0, f.Sports.Removed.Count);
    }

    [TestMethod]
    [DataRow("courts")]
    [DataRow("matches")]
    [DataRow("preferences")]
    public async Task DeleteAsync_SportInUse_ReturnsConflictAndKeepsTheSport(string usedBy)
    {
        var sport = TestData.NewSport("Football");
        switch (usedBy)
        {
            case "courts":
                sport.Courts.Add(new CourtSport());
                break;
            case "matches":
                sport.Events.Add(new Event());
                break;
            default:
                sport.Preferences.Add(new SportPreference());
                break;
        }

        var f = new Fixture(sport);

        var response = await f.Sut.DeleteAsync(sport.Id);

        ResponseAssert.HasStatus(ServiceStatus.Conflict, response);
        ResponseAssert.HasError(AdminSportMessages.InUse, response);
        Assert.AreEqual(0, f.Sports.Removed.Count);
        Assert.AreEqual(0, f.Sports.SaveCount);
    }

    [TestMethod]
    public async Task DeleteAsync_UnusedSport_RemovesItAndSavesOnce()
    {
        var sport = TestData.NewSport("Football");
        var f = new Fixture(sport, TestData.NewSport("Tennis"));

        var response = await f.Sut.DeleteAsync(sport.Id);

        ResponseAssert.Succeeded(response);
        Assert.AreEqual(sport.Id, response.ResponseData);
        Assert.AreSame(sport, f.Sports.Removed.Single());
        Assert.AreEqual(1, f.Sports.SaveCount);
    }
}
