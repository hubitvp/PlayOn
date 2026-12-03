using PlayOn.Common.Enums;
using PlayOn.Data.Models;
using PlayOn.Services.Data.AdminSports;
using PlayOn.Services.Data.AdminSports.RequestData;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for AdminSportDataBuilderTests.</summary>
[TestClass]
public class AdminSportDataBuilderTests
{
    private static AdminSportRow CreateRow()
    {
        return new AdminSportRow
        {
            Id = ModelFactory.Id(7),
            Name = "Padel",
            Icon = SportIcon.TableTennisPaddle,
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4,
            CourtsCount = 3,
            MatchesCount = 5,
            PreferencesCount = 8
        };
    }

    /// <summary>Verifies Sport Projection Maps Fields And Counts Related Records.</summary>
    [TestMethod]
    public void SportProjection_MapsFieldsAndCountsRelatedRecords()
    {
        var sport = ModelFactory.CreateSport(7, "Padel", SportIcon.TableTennisPaddle, 2, 4);
        sport.Courts.Add(new CourtSport());
        sport.Courts.Add(new CourtSport());
        sport.Events.Add(new Event());
        sport.Events.Add(new Event());
        sport.Events.Add(new Event());
        sport.Preferences.Add(new SportPreference());

        var result = AdminSportDataBuilder.SportProjection().Compile()(sport);

        Assert.AreEqual(sport.Id, result.Id);
        Assert.AreEqual("Padel", result.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, result.Icon);
        Assert.AreEqual(2, result.DefaultMinPlayers);
        Assert.AreEqual(4, result.DefaultMaxPlayers);
        Assert.AreEqual(2, result.CourtsCount);
        Assert.AreEqual(3, result.MatchesCount);
        Assert.AreEqual(1, result.PreferencesCount);
    }

    /// <summary>Verifies Sport Projection Sport Without Relations Has Zero Counts.</summary>
    [TestMethod]
    public void SportProjection_SportWithoutRelations_HasZeroCounts()
    {
        var sport = ModelFactory.CreateSport();

        var result = AdminSportDataBuilder.SportProjection().Compile()(sport);

        Assert.AreEqual(0, result.CourtsCount);
        Assert.AreEqual(0, result.MatchesCount);
        Assert.AreEqual(0, result.PreferencesCount);
    }

    /// <summary>Verifies Sport To Response Model Maps Every Field.</summary>
    [TestMethod]
    public void SportToResponseModel_MapsEveryField()
    {
        var row = CreateRow();

        var result = AdminSportDataBuilder.SportToResponseModel(row);

        Assert.AreEqual(row.Id, result.Id);
        Assert.AreEqual("Padel", result.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, result.Icon);
        Assert.AreEqual(2, result.DefaultMinPlayers);
        Assert.AreEqual(4, result.DefaultMaxPlayers);
        Assert.AreEqual(3, result.CourtsCount);
        Assert.AreEqual(5, result.MatchesCount);
        Assert.AreEqual(8, result.PreferencesCount);
    }

    /// <summary>Verifies Sport To Edit Response Model Maps Editable Fields.</summary>
    [TestMethod]
    public void SportToEditResponseModel_MapsEditableFields()
    {
        var sport = ModelFactory.CreateSport(3, "Handball", SportIcon.Handball, 8, 14);

        var result = AdminSportDataBuilder.SportToEditResponseModel(sport);

        Assert.AreEqual(sport.Id, result.Id);
        Assert.AreEqual("Handball", result.Name);
        Assert.AreEqual(SportIcon.Handball, result.Icon);
        Assert.AreEqual(8, result.DefaultMinPlayers);
        Assert.AreEqual(14, result.DefaultMaxPlayers);
    }

    /// <summary>Verifies To Entity Maps Fields And Trims Name.</summary>
    [TestMethod]
    public void ToEntity_MapsFieldsAndTrimsName()
    {
        var request = new AdminSportCreateRequestData
        {
            Name = "  Padel  ",
            Icon = SportIcon.TableTennisPaddle,
            DefaultMinPlayers = 2,
            DefaultMaxPlayers = 4
        };

        var result = AdminSportDataBuilder.ToEntity(request);

        Assert.AreEqual("Padel", result.Name);
        Assert.AreEqual(SportIcon.TableTennisPaddle, result.Icon);
        Assert.AreEqual(2, result.DefaultMinPlayers);
        Assert.AreEqual(4, result.DefaultMaxPlayers);
    }

    /// <summary>Verifies To Entity Generates ANew Id For Every Call.</summary>
    [TestMethod]
    public void ToEntity_GeneratesANewIdForEveryCall()
    {
        var request = new AdminSportCreateRequestData { Name = "Padel", DefaultMinPlayers = 2, DefaultMaxPlayers = 4 };

        var first = AdminSportDataBuilder.ToEntity(request);
        var second = AdminSportDataBuilder.ToEntity(request);

        Assert.AreNotEqual(Guid.Empty, first.Id);
        Assert.AreNotEqual(first.Id, second.Id);
    }

    /// <summary>Verifies Apply To Entity Overwrites Fields And Keeps The Id.</summary>
    [TestMethod]
    public void ApplyToEntity_OverwritesFieldsAndKeepsTheId()
    {
        var target = ModelFactory.CreateSport(9, "Old name", SportIcon.Football, 6, 22);
        var request = new AdminSportUpdateRequestData
        {
            SportId = target.Id,
            Name = "  New name ",
            Icon = SportIcon.Rugby,
            DefaultMinPlayers = 10,
            DefaultMaxPlayers = 30
        };

        AdminSportDataBuilder.ApplyToEntity(request, target);

        Assert.AreEqual(ModelFactory.Id(9), target.Id);
        Assert.AreEqual("New name", target.Name);
        Assert.AreEqual(SportIcon.Rugby, target.Icon);
        Assert.AreEqual(10, target.DefaultMinPlayers);
        Assert.AreEqual(30, target.DefaultMaxPlayers);
    }
}
