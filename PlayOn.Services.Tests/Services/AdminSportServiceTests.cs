using Microsoft.EntityFrameworkCore;
using PlayOn.Common.ApplicationConstants;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Constants;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Data.AdminSports.RequestData;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for AdminSportServiceTests.</summary>
[TestClass]
public sealed class AdminSportServiceTests : PlayOnServiceTest
{
    private static async Task<(PlayOnDbContext DbContext, IAdminSportService AdminSportService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var adminSportService = serviceProvider.GetRequiredService<IAdminSportService>();
        return (dbContext, adminSportService);
    }

    private static async Task PersistAsync(PlayOnDbContext dbContext, params object[] entities)
    {
        dbContext.AddRange(entities);
        await dbContext.SaveChangesAsync();
    }

    private static AdminSportCreateRequestData ValidCreate(string name = "Padel") => new()
    {
        Name = name,
        Icon = SportIcon.TableTennisPaddle,
        DefaultMinPlayers = 2,
        DefaultMaxPlayers = 8
    };

    private static AdminSportUpdateRequestData ValidUpdate(Guid id, string name = "Padel") => new()
    {
        SportId = id,
        Name = name,
        Icon = SportIcon.TableTennisPaddle,
        DefaultMinPlayers = 2,
        DefaultMaxPlayers = 8
    };

    // ---------------- GetSportsAsync ----------------

    /// <summary>Verifies GetSportsAsync NullQuery Throws behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_NullQuery_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(
            () => adminSportService.GetSportsAsync(null!, new PageRequestData()));
    }

    /// <summary>Verifies GetSportsAsync TooLongSearch IsInvalid behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_TooLongSearch_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var query = new AdminSportQueryRequestData { Search = new string('a', MatchRules.SearchTermMaxLength + 1) };

        var response = await adminSportService.GetSportsAsync(query, new PageRequestData());

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Verifies GetSportsAsync ReturnsAllSportsOrderedByName behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_ReturnsAllSportsOrderedByName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await PersistAsync(dbContext, TestData.NewSport("Tennis"), TestData.NewSport("Basketball"), TestData.NewSport("Football"));

        var response = await adminSportService.GetSportsAsync(new AdminSportQueryRequestData(), new PageRequestData());

        ResponseAssert.IsSuccess(response);
        CollectionAssert.AreEqual(
            new[] { "Basketball", "Football", "Tennis" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
    }

    /// <summary>Verifies GetSportsAsync SearchFiltersByNameAndTrimsTheTerm behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_SearchFiltersByNameAndTrimsTheTerm()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await PersistAsync(dbContext, TestData.NewSport("Table tennis"), TestData.NewSport("Tennis"), TestData.NewSport("Football"));

        var response = await adminSportService.GetSportsAsync(
            new AdminSportQueryRequestData { Search = "  ennis " }, new PageRequestData());

        CollectionAssert.AreEqual(
            new[] { "Table tennis", "Tennis" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
        Assert.AreEqual(2, response.ResponseData.PageInfo.TotalItemsCount);
    }

    /// <summary>Verifies GetSportsAsync WhitespaceSearch IsIgnored behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_WhitespaceSearch_IsIgnored()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await PersistAsync(dbContext, TestData.NewSport("Tennis"), TestData.NewSport("Football"));

        var response = await adminSportService.GetSportsAsync(
            new AdminSportQueryRequestData { Search = "   " }, new PageRequestData());

        Assert.AreEqual(2, response.ResponseData.PageItems.Count);
    }

    /// <summary>Verifies GetSportsAsync MapsTheSportAndItsUsageCounts behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_MapsTheSportAndItsUsageCounts()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle, 2, 8);
        var court = TestData.NewCourt(sports: sport);
        TestData.NewCourt(sports: sport);
        TestData.NewMatch(TestData.NewUser(), sport, court, TestData.NewVenue()); // adds an event to the sport
        TestData.NewPreference(TestData.NewUser(), sport, SkillLevel.Beginner);
        TestData.NewPreference(TestData.NewUser(), sport, SkillLevel.Advanced);
        TestData.NewPreference(TestData.NewUser(), sport, SkillLevel.Advanced);
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.GetSportsAsync(new AdminSportQueryRequestData(), new PageRequestData());

        var item = response.ResponseData.PageItems.Single();
        Assert.AreEqual(sport.Id, item.Id);
        Assert.AreEqual("Padel", item.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, item.Icon);
        Assert.AreEqual(2, item.DefaultMinPlayers);
        Assert.AreEqual(8, item.DefaultMaxPlayers);
        Assert.AreEqual(2, item.CourtsCount);
        Assert.AreEqual(1, item.MatchesCount);
        Assert.AreEqual(3, item.PreferencesCount);
    }

    /// <summary>Verifies GetSportsAsync ReturnsTheRequestedPage behavior.</summary>
    [TestMethod]
    public async Task GetSportsAsync_ReturnsTheRequestedPage()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        for (var i = 1; i <= 5; i++)
        {
            await PersistAsync(dbContext, TestData.NewSport($"Sport {i}"));
        }

        var response = await adminSportService.GetSportsAsync(
            new AdminSportQueryRequestData(), new PageRequestData { PageNumber = 2, PageSize = 2 });

        CollectionAssert.AreEqual(
            new[] { "Sport 3", "Sport 4" },
            response.ResponseData.PageItems.Select(x => x.Name).ToList());
        Assert.AreEqual(3, response.ResponseData.PageInfo.TotalPages);
        Assert.AreEqual(5, response.ResponseData.PageInfo.TotalItemsCount);
    }

    // ---------------- GetForEditAsync ----------------

    /// <summary>Verifies GetForEditAsync EmptyId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_EmptyId_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.GetForEditAsync(Guid.Empty);

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies GetForEditAsync UnknownSport ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_UnknownSport_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.GetForEditAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies GetForEditAsync ReturnsTheSport behavior.</summary>
    [TestMethod]
    public async Task GetForEditAsync_ReturnsTheSport()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport("Padel", SportIcon.TableTennisPaddle, 2, 8);
        await PersistAsync(dbContext, sport, TestData.NewSport("Other"));

        var response = await adminSportService.GetForEditAsync(sport.Id);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(sport.Id, response.ResponseData.Id);
        Assert.AreEqual("Padel", response.ResponseData.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, response.ResponseData.Icon);
        Assert.AreEqual(2, response.ResponseData.DefaultMinPlayers);
        Assert.AreEqual(8, response.ResponseData.DefaultMaxPlayers);
    }

    // ---------------- CreateAsync ----------------

    /// <summary>Provides CreateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => adminSportService.CreateAsync(null!));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("A")]
    /// <summary>Provides CreateAsync NameTooShort IsInvalid behavior.</summary>
    [DataRow("   B   ")]
    public async Task CreateAsync_NameTooShort_IsInvalid(string name)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.CreateAsync(ValidCreate(name));

        ResponseAssert.IsInvalidInput(response);
        Assert.AreEqual(0, await dbContext.Sports.CountAsync());
    }

    /// <summary>Provides CreateAsync NameTooLong IsInvalid behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_NameTooLong_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.CreateAsync(ValidCreate(new string('x', SportNameMax + 1)));

        ResponseAssert.IsInvalidInput(response);
    }

    private const int SportNameMax = PlayOn.Common.EntityConstants.SportConstants.NameMaxLength;

    /// <summary>Provides CreateAsync MinimumPlayersAboveMaximum IsInvalid behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_MinimumPlayersAboveMaximum_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var request = ValidCreate();
        request.DefaultMinPlayers = 9;
        request.DefaultMaxPlayers = 4;

        var response = await adminSportService.CreateAsync(request);

        ResponseAssert.IsInvalid(response, "Minimum players cannot be more than maximum players.", nameof(request.DefaultMinPlayers));
    }

    [TestMethod]
    [DataRow(1, 8)]
    /// <summary>Provides CreateAsync PlayerLimitsOutOfRange AreInvalid behavior.</summary>
    [DataRow(2, 61)]
    public async Task CreateAsync_PlayerLimitsOutOfRange_AreInvalid(int min, int max)
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var request = ValidCreate();
        request.DefaultMinPlayers = min;
        request.DefaultMaxPlayers = max;

        var response = await adminSportService.CreateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Provides CreateAsync UndefinedIcon IsInvalid behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_UndefinedIcon_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var request = ValidCreate();
        request.Icon = (SportIcon)999;

        var response = await adminSportService.CreateAsync(request);

        ResponseAssert.IsInvalidInput(response);
    }

    /// <summary>Provides CreateAsync DuplicateName IsRejected behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_DuplicateName_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await PersistAsync(dbContext, TestData.NewSport("Padel"));

        var response = await adminSportService.CreateAsync(ValidCreate("Padel"));

        ResponseAssert.IsInvalid(response, AdminSportMessages.DuplicateName, nameof(AdminSportCreateRequestData.Name));
        Assert.AreEqual(1, await dbContext.Sports.CountAsync());
    }

    /// <summary>Provides CreateAsync DuplicateNameIgnoresSurroundingSpaces behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_DuplicateNameIgnoresSurroundingSpaces()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await PersistAsync(dbContext, TestData.NewSport("Padel"));

        var response = await adminSportService.CreateAsync(ValidCreate("  Padel  "));

        ResponseAssert.IsInvalid(response, AdminSportMessages.DuplicateName);
    }

    /// <summary>Provides CreateAsync ValidRequest SavesTheSportAndReturnsItsId behavior.</summary>
    [TestMethod]
    public async Task CreateAsync_ValidRequest_SavesTheSportAndReturnsItsId()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.CreateAsync(ValidCreate("  Padel  "));

        ResponseAssert.IsSuccess(response);
        var sport = await dbContext.Sports.SingleAsync();
        Assert.AreEqual(sport.Id, response.ResponseData);
        Assert.AreEqual("Padel", sport.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, sport.Icon);
        Assert.AreEqual(2, sport.DefaultMinPlayers);
        Assert.AreEqual(8, sport.DefaultMaxPlayers);
    }

    // ---------------- UpdateAsync ----------------

    /// <summary>Verifies UpdateAsync NullRequest Throws behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_NullRequest_Throws()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => adminSportService.UpdateAsync(null!));
    }

    /// <summary>Verifies UpdateAsync EmptySportId IsInvalid behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_EmptySportId_IsInvalid()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.UpdateAsync(ValidUpdate(Guid.Empty));

        ResponseAssert.IsInvalid(response, "The sport is not valid.");
    }

    /// <summary>Verifies UpdateAsync InvalidFields AreRejectedBeforeLookingUpTheSport behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_InvalidFields_AreRejectedBeforeLookingUpTheSport()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport("Padel");
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.UpdateAsync(ValidUpdate(sport.Id, "A"));

        ResponseAssert.IsInvalidInput(response);
        Assert.AreEqual(
            "Padel",
            await dbContext.Sports.AsNoTracking().Where(x => x.Id == sport.Id).Select(x => x.Name).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync UnknownSport ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_UnknownSport_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.UpdateAsync(ValidUpdate(Guid.NewGuid()));

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies UpdateAsync NameOfAnotherSport IsRejected behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_NameOfAnotherSport_IsRejected()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport("Padel");
        await PersistAsync(dbContext, sport, TestData.NewSport("Tennis"));

        var response = await adminSportService.UpdateAsync(ValidUpdate(sport.Id, "Tennis"));

        ResponseAssert.IsInvalid(response, AdminSportMessages.DuplicateName, nameof(AdminSportUpdateRequestData.Name));
        Assert.AreEqual(
            "Padel",
            await dbContext.Sports.AsNoTracking().Where(x => x.Id == sport.Id).Select(x => x.Name).SingleAsync());
    }

    /// <summary>Verifies UpdateAsync KeepingTheOwnName Succeeds behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_KeepingTheOwnName_Succeeds()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport("Padel", SportIcon.Football, 2, 4);
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.UpdateAsync(ValidUpdate(sport.Id, "Padel"));

        ResponseAssert.IsSuccess(response);
        var savedSport = await dbContext.Sports.AsNoTracking().SingleAsync(x => x.Id == sport.Id);
        Assert.AreEqual(SportIcon.TableTennisPaddle, savedSport.Icon);
        Assert.AreEqual(8, savedSport.DefaultMaxPlayers);
    }

    /// <summary>Verifies UpdateAsync ValidRequest UpdatesTheSportAndSaves behavior.</summary>
    [TestMethod]
    public async Task UpdateAsync_ValidRequest_UpdatesTheSportAndSaves()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport("Old name", SportIcon.Football, 3, 5);
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.UpdateAsync(ValidUpdate(sport.Id, "  New name  "));

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(sport.Id, response.ResponseData);
        var savedSport = await dbContext.Sports.AsNoTracking().SingleAsync(x => x.Id == sport.Id);
        Assert.AreEqual("New name", savedSport.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, savedSport.Icon);
        Assert.AreEqual(2, savedSport.DefaultMinPlayers);
        Assert.AreEqual(8, savedSport.DefaultMaxPlayers);
    }

    // ---------------- DeleteAsync ----------------

    /// <summary>Verifies DeleteAsync EmptyId ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_EmptyId_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.DeleteAsync(Guid.Empty);

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies DeleteAsync UnknownSport ReturnsNotFound behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_UnknownSport_ReturnsNotFound()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await adminSportService.DeleteAsync(Guid.NewGuid());

        ResponseAssert.HasStatus(response, ServiceStatus.NotFound);
    }

    /// <summary>Verifies DeleteAsync SportUsedByACourt IsAConflict behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_SportUsedByACourt_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport();
        TestData.NewCourt(sports: sport);
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.DeleteAsync(sport.Id);

        ResponseAssert.IsConflict(response, AdminSportMessages.InUse);
        Assert.AreEqual(1, await dbContext.Sports.CountAsync());
    }

    /// <summary>Verifies DeleteAsync SportUsedByAMatch IsAConflict behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_SportUsedByAMatch_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport();
        var court = TestData.NewCourt();
        TestData.NewMatch(TestData.NewUser(), sport, court, TestData.NewVenue());
        sport.Courts.Clear(); // only the event uses the sport
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.DeleteAsync(sport.Id);

        ResponseAssert.IsConflict(response, AdminSportMessages.InUse);
    }

    /// <summary>Verifies DeleteAsync SportUsedByAPreference IsAConflict behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_SportUsedByAPreference_IsAConflict()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport();
        TestData.NewPreference(TestData.NewUser(), sport, SkillLevel.Intermediate);
        await PersistAsync(dbContext, sport);

        var response = await adminSportService.DeleteAsync(sport.Id);

        ResponseAssert.IsConflict(response, AdminSportMessages.InUse);
    }

    /// <summary>Verifies DeleteAsync UnusedSport IsRemoved behavior.</summary>
    [TestMethod]
    public async Task DeleteAsync_UnusedSport_IsRemoved()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, adminSportService) = await CreateServicesAsync(scope.ServiceProvider);

        var sport = TestData.NewSport();
        var other = TestData.NewSport();
        await PersistAsync(dbContext, sport, other);

        var response = await adminSportService.DeleteAsync(sport.Id);

        ResponseAssert.IsSuccess(response);
        Assert.AreEqual(sport.Id, response.ResponseData);
        CollectionAssert.AreEqual(new[] { other.Id }, await dbContext.Sports.Select(x => x.Id).ToArrayAsync());
    }
}
