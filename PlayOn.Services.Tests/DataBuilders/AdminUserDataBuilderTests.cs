using PlayOn.Services.Data.AdminUsers;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for AdminUserDataBuilderTests.</summary>
[TestClass]
public class AdminUserDataBuilderTests
{
    /// <summary>Verifies User Projection Maps Every Field.</summary>
    [TestMethod]
    public void UserProjection_MapsEveryField()
    {
        var user = ModelFactory.CreateUser(4, "Jordan Lee", "Varna", "jordan@example.com", false, 12, 90);

        var result = AdminUserDataBuilder.UserProjection().Compile()(user);

        Assert.AreEqual(user.Id, result.Id);
        Assert.AreEqual("Jordan Lee", result.DisplayName);
        Assert.AreEqual("jordan@example.com", result.Email);
        Assert.AreEqual("Varna", result.City);
        Assert.IsFalse(result.IsActive);
        Assert.AreEqual(12, result.MatchesPlayed);
        Assert.AreEqual(90, result.ReliabilityScore);
    }

    /// <summary>Verifies User Projection Missing Email And Reliability Stay Null.</summary>
    [TestMethod]
    public void UserProjection_MissingEmailAndReliability_StayNull()
    {
        var user = ModelFactory.CreateUser(email: null, reliability: null);

        var result = AdminUserDataBuilder.UserProjection().Compile()(user);

        Assert.IsNull(result.Email);
        Assert.IsNull(result.ReliabilityScore);
    }

    /// <summary>Verifies User To Response Model Uses The Given Administrator Flag.</summary>
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void UserToResponseModel_UsesTheGivenAdministratorFlag(bool isAdministrator)
    {
        var row = new AdminUserRow
        {
            Id = ModelFactory.Id(2),
            DisplayName = "Sam Taylor",
            Email = "sam@example.com",
            City = "Plovdiv",
            IsActive = true,
            MatchesPlayed = 18,
            ReliabilityScore = 96
        };

        var result = AdminUserDataBuilder.UserToResponseModel(row, isAdministrator);

        Assert.AreEqual(isAdministrator, result.IsAdministrator);
        Assert.AreEqual(row.Id, result.Id);
        Assert.AreEqual("Sam Taylor", result.DisplayName);
        Assert.AreEqual("sam@example.com", result.Email);
        Assert.AreEqual("Plovdiv", result.City);
        Assert.IsTrue(result.IsActive);
        Assert.AreEqual(18, result.MatchesPlayed);
        Assert.AreEqual(96, result.ReliabilityScore);
    }

    /// <summary>Verifies User To Response Model Null Optional Values Are Passed Through.</summary>
    [TestMethod]
    public void UserToResponseModel_NullOptionalValues_ArePassedThrough()
    {
        var row = new AdminUserRow { DisplayName = "Casey", City = "Ruse", Email = null, ReliabilityScore = null };

        var result = AdminUserDataBuilder.UserToResponseModel(row, false);

        Assert.IsNull(result.Email);
        Assert.IsNull(result.ReliabilityScore);
    }
}
