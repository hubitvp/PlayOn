using Microsoft.EntityFrameworkCore;
using PlayOn.Common.Enums;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Services.Contracts;
using PlayOn.Services.Data;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.Services;

/// <summary>Provides tests for SportServiceTests.</summary>
[TestClass]
public sealed class SportServiceTests : PlayOnServiceTest
{
    private static async Task<(PlayOnDbContext DbContext, ISportService SportService)> CreateServicesAsync(
        IServiceProvider serviceProvider)
    {
        var dbContext = serviceProvider.GetRequiredService<PlayOnDbContext>();
        await dbContext.Database.EnsureCreatedAsync();
        var sportService = serviceProvider.GetRequiredService<ISportService>();
        return (dbContext, sportService);
    }

    /// <summary>Verifies GetSportOptionsAsync NoSports ReturnsEmptyList behavior.</summary>
    [TestMethod]
    public async Task GetSportOptionsAsync_NoSports_ReturnsEmptyList()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (_, sportService) = await CreateServicesAsync(scope.ServiceProvider);

        var response = await sportService.GetSportOptionsAsync();

        Assert.IsTrue(response.IsSuccess);
        Assert.AreEqual(ServiceStatus.Success, response.Status);
        Assert.AreEqual(0, response.ResponseData.Count);
    }

    /// <summary>Verifies GetSportOptionsAsync ReturnsAllSportsOrderedByName behavior.</summary>
    [TestMethod]
    public async Task GetSportOptionsAsync_ReturnsAllSportsOrderedByName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, sportService) = await CreateServicesAsync(scope.ServiceProvider);
        var tennis = TestData.NewSport("Tennis");
        var basketball = TestData.NewSport("Basketball");
        var football = TestData.NewSport("Football");
        dbContext.Sports.AddRange(tennis, basketball, football);
        await dbContext.SaveChangesAsync();

        var response = await sportService.GetSportOptionsAsync();

        Assert.IsTrue(response.IsSuccess);
        CollectionAssert.AreEqual(
            new[] { "Basketball", "Football", "Tennis" },
            response.ResponseData.Select(x => x.Name).ToList());
    }

    /// <summary>Verifies GetSportOptionsAsync MapsIdAndName behavior.</summary>
    [TestMethod]
    public async Task GetSportOptionsAsync_MapsIdAndName()
    {
        await using var scope = ServiceProvider.CreateAsyncScope();
        var (dbContext, sportService) = await CreateServicesAsync(scope.ServiceProvider);
        var sport = TestData.NewSport("Volleyball", SportIcon.Volleyball);
        dbContext.Sports.Add(sport);
        await dbContext.SaveChangesAsync();

        var response = await sportService.GetSportOptionsAsync();

        var option = response.ResponseData.Single();
        Assert.AreEqual(sport.Id, option.Id);
        Assert.AreEqual("Volleyball", option.Name);
    }
}
