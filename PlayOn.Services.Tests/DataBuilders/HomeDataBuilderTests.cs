using PlayOn.Common.Enums;
using PlayOn.Services.DataBuilders;
using PlayOn.Services.Tests.Substitutes;

namespace PlayOn.Services.Tests.DataBuilders;

/// <summary>Contains tests for HomeDataBuilderTests.</summary>
[TestClass]
public class HomeDataBuilderTests
{
    /// <summary>Verifies Home Sport Options Projection Maps Id And Name.</summary>
    [TestMethod]
    public void HomeSportOptionsProjection_MapsIdAndName()
    {
        var sport = ModelFactory.CreateSport(4, "Basketball", SportIcon.Basketball);

        var result = HomeDataBuilder.HomeSportOptionsProjection().Compile()(sport);

        Assert.AreEqual(sport.Id, result.Id);
        Assert.AreEqual("Basketball", result.Name);
    }

    /// <summary>Verifies Home Match Card Projection Maps Match Sport And Venue Fields.</summary>
    [TestMethod]
    public void HomeMatchCardProjection_MapsMatchSportAndVenueFields()
    {
        var match = ModelFactory.CreateMatch(9, MatchStatus.Confirmed);

        var result = HomeDataBuilder.HomeMatchCardProjection().Compile()(match);

        Assert.AreEqual(match.Id, result.Id);
        Assert.AreEqual("Saturday Morning Football", result.Title);
        Assert.AreEqual("Football", result.SportName);
        Assert.AreEqual(SportIcon.Football, result.SportIcon);
        Assert.AreEqual("Central Sports Park", result.VenueName);
        Assert.AreEqual("Sofia", result.City);
        Assert.AreEqual(ModelFactory.SampleDate, result.Date);
        Assert.AreEqual(ModelFactory.SampleStart, result.StartsAt);
        Assert.AreEqual(90, result.DurationMinutes);
        Assert.AreEqual(22, result.MaxPlayers);
        Assert.AreEqual(SkillLevel.Beginner, result.MinSkill);
        Assert.AreEqual(7.5m, result.PricePerPlayer);
        Assert.AreEqual(MatchStatus.Confirmed, result.Status);
    }

    /// <summary>Verifies Home Match Card Projection Counts Joined And Waitlisted Separately.</summary>
    [TestMethod]
    public void HomeMatchCardProjection_CountsJoinedAndWaitlistedSeparately()
    {
        var match = ModelFactory.CreateMatch();
        ModelFactory.AddParticipant(match, 1, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 2, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 3, ParticipantStatus.Joined);
        ModelFactory.AddParticipant(match, 4, ParticipantStatus.Waitlisted);
        ModelFactory.AddParticipant(match, 5, ParticipantStatus.Waitlisted);
        ModelFactory.AddParticipant(match, 6, ParticipantStatus.Cancelled);
        ModelFactory.AddParticipant(match, 7, ParticipantStatus.NoShow);

        var result = HomeDataBuilder.HomeMatchCardProjection().Compile()(match);

        Assert.AreEqual(3, result.Joined);
        Assert.AreEqual(2, result.Waitlisted);
    }

    /// <summary>Verifies Home Match Card Projection No Participants Counts Are Zero.</summary>
    [TestMethod]
    public void HomeMatchCardProjection_NoParticipants_CountsAreZero()
    {
        var match = ModelFactory.CreateMatch();

        var result = HomeDataBuilder.HomeMatchCardProjection().Compile()(match);

        Assert.AreEqual(0, result.Joined);
        Assert.AreEqual(0, result.Waitlisted);
    }
}
