using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PlayOn.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddComments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<TimeOnly>(
                name: "StartsAt",
                table: "Venues",
                type: "time",
                nullable: false,
                comment: "Time the event starts",
                oldClrType: typeof(TimeOnly),
                oldType: "time");

            migrationBuilder.AlterColumn<TimeOnly>(
                name: "OpensAt",
                table: "Venues",
                type: "time",
                nullable: false,
                comment: "Time the venue opens",
                oldClrType: typeof(TimeOnly),
                oldType: "time");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Venues",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                comment: "Name of the venue",
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<decimal>(
                name: "Longitude",
                table: "Venues",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: false,
                comment: "Geographic longitude of the venue",
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6);

            migrationBuilder.AlterColumn<decimal>(
                name: "Latitude",
                table: "Venues",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: false,
                comment: "Geographic latitude of the venue",
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6);

            migrationBuilder.AlterColumn<bool>(
                name: "IsDeleted",
                table: "Venues",
                type: "bit",
                nullable: false,
                comment: "Soft-delete flag indicating whether the venue has been deleted",
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "Date",
                table: "Venues",
                type: "date",
                nullable: false,
                comment: "Date of the event held at the venue",
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.AlterColumn<TimeOnly>(
                name: "ClosesAt",
                table: "Venues",
                type: "time",
                nullable: false,
                comment: "Time the venue closes",
                oldClrType: typeof(TimeOnly),
                oldType: "time");

            migrationBuilder.AlterColumn<string>(
                name: "City",
                table: "Venues",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                comment: "City in which the venue is located",
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60);

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "Venues",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                comment: "Street address of the venue",
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150);

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Venues",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Unique identifier of the venue",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Sports",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                comment: "Name of the sport",
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<int>(
                name: "Icon",
                table: "Sports",
                type: "int",
                nullable: false,
                comment: "Icon used to visually represent the sport",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "DefaultMinPlayers",
                table: "Sports",
                type: "int",
                nullable: false,
                comment: "Default minimum number of players for a match of this sport",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "DefaultMaxPlayers",
                table: "Sports",
                type: "int",
                nullable: false,
                comment: "Default maximum number of players for a match of this sport",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Sports",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Unique identifier of the sport",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<int>(
                name: "SkillLevel",
                table: "SportPreferences",
                type: "int",
                nullable: false,
                comment: "Skill level of the user in the preferred sport",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<Guid>(
                name: "SportId",
                table: "SportPreferences",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the preferred sport",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "SportPreferences",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the user who owns the preference",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<int>(
                name: "Score",
                table: "PlayerRatings",
                type: "int",
                nullable: false,
                comment: "Numeric score given to the rated user",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<bool>(
                name: "IsHidden",
                table: "PlayerRatings",
                type: "bit",
                nullable: false,
                comment: "Indicates whether the rating is hidden from public view",
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<string>(
                name: "Comment",
                table: "PlayerRatings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true,
                comment: "Optional text comment accompanying the rating",
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300,
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "RatedUserId",
                table: "PlayerRatings",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the user who received the rating",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "RaterId",
                table: "PlayerRatings",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the user who gave the rating",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "PlayerRatings",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the match the rating was given for",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the user receiving the notification",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<int>(
                name: "Type",
                table: "Notifications",
                type: "int",
                nullable: false,
                comment: "Type of the notification",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "Message",
                table: "Notifications",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                comment: "Text content of the notification",
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300);

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: true,
                comment: "Optional identifier of the match the notification relates to",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true);

            migrationBuilder.AlterColumn<bool>(
                name: "IsRead",
                table: "Notifications",
                type: "bit",
                nullable: false,
                comment: "Indicates whether the user has read the notification",
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedOn",
                table: "Notifications",
                type: "datetime2",
                nullable: false,
                comment: "Date and time the notification was created",
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Unique identifier of the notification",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<DateTime>(
                name: "StatusChangedOn",
                table: "MatchParticipants",
                type: "datetime2",
                nullable: false,
                comment: "Date and time the participation status last changed",
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "MatchParticipants",
                type: "int",
                nullable: false,
                comment: "Current status of the participation",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<DateTime>(
                name: "JoinedOn",
                table: "MatchParticipants",
                type: "datetime2",
                nullable: false,
                comment: "Date and time the user joined the match",
                oldClrType: typeof(DateTime),
                oldType: "datetime2");

            migrationBuilder.AlterColumn<bool>(
                name: "IsLateCancel",
                table: "MatchParticipants",
                type: "bit",
                nullable: false,
                comment: "Indicates whether the user cancelled too close to the start of the match",
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "MatchParticipants",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the participating user",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "MatchParticipants",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the match",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "Matches",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                comment: "Title of the match",
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "Matches",
                type: "int",
                nullable: false,
                comment: "Current status of the match",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "Matches",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                comment: "Concurrency token used for optimistic concurrency control",
                oldClrType: typeof(byte[]),
                oldType: "rowversion",
                oldRowVersion: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "PricePerPlayer",
                table: "Matches",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                comment: "Price each player pays to participate in the match",
                oldClrType: typeof(decimal),
                oldType: "decimal(10,2)",
                oldPrecision: 10,
                oldScale: 2);

            migrationBuilder.AlterColumn<Guid>(
                name: "OrganiserId",
                table: "Matches",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the user who organises the match",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<int>(
                name: "MinSkill",
                table: "Matches",
                type: "int",
                nullable: false,
                comment: "Minimum skill level required to join the match",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "MinPlayers",
                table: "Matches",
                type: "int",
                nullable: false,
                comment: "Minimum number of players required for the match to take place",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "MaxSkill",
                table: "Matches",
                type: "int",
                nullable: false,
                comment: "Maximum skill level allowed to join the match",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "MaxPlayers",
                table: "Matches",
                type: "int",
                nullable: false,
                comment: "Maximum number of players allowed to join the match",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<bool>(
                name: "IsDeleted",
                table: "Matches",
                type: "bit",
                nullable: false,
                comment: "Soft-delete flag indicating whether the match has been deleted",
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<int>(
                name: "DurationMinutes",
                table: "Matches",
                type: "int",
                nullable: false,
                comment: "Duration of the match in minutes",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Matches",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                comment: "Optional description of the match",
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CancelReason",
                table: "Matches",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                comment: "Optional reason given when the match was cancelled",
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Matches",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Unique identifier of the match",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "VenueId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the venue where the event takes place",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "CourtId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the court where the event takes place",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "SportId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the sport being played",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the match this event belongs to",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "SportId",
                table: "CourtSports",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the sport",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<Guid>(
                name: "CourtId",
                table: "CourtSports",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Identifier of the court",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<int>(
                name: "Surface",
                table: "Courts",
                type: "int",
                nullable: false,
                comment: "Type of playing surface of the court",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Courts",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                comment: "Name of the court",
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<decimal>(
                name: "HourlyPrice",
                table: "Courts",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                comment: "Price for renting the court for one hour",
                oldClrType: typeof(decimal),
                oldType: "decimal(10,2)",
                oldPrecision: 10,
                oldScale: 2);

            migrationBuilder.AlterColumn<int>(
                name: "Capacity",
                table: "Courts",
                type: "int",
                nullable: false,
                comment: "Maximum number of people the court can accommodate",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Courts",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Unique identifier of the court",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");

            migrationBuilder.AlterColumn<int>(
                name: "ReliabilityScore",
                table: "AspNetUsers",
                type: "int",
                nullable: true,
                comment: "Optional reliability score of the member",
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "MatchesPlayed",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                comment: "Total number of matches the member has played",
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<bool>(
                name: "IsActive",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                comment: "Indicates whether the member account is active",
                oldClrType: typeof(bool),
                oldType: "bit");

            migrationBuilder.AlterColumn<string>(
                name: "DisplayName",
                table: "AspNetUsers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                comment: "Public display name of the member",
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<string>(
                name: "City",
                table: "AspNetUsers",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                comment: "City in which the member lives or plays",
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60);

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: false,
                comment: "Unique identifier of the user",
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<TimeOnly>(
                name: "StartsAt",
                table: "Venues",
                type: "time",
                nullable: false,
                oldClrType: typeof(TimeOnly),
                oldType: "time",
                oldComment: "Time the event starts");

            migrationBuilder.AlterColumn<TimeOnly>(
                name: "OpensAt",
                table: "Venues",
                type: "time",
                nullable: false,
                oldClrType: typeof(TimeOnly),
                oldType: "time",
                oldComment: "Time the venue opens");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Venues",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80,
                oldComment: "Name of the venue");

            migrationBuilder.AlterColumn<decimal>(
                name: "Longitude",
                table: "Venues",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6,
                oldComment: "Geographic longitude of the venue");

            migrationBuilder.AlterColumn<decimal>(
                name: "Latitude",
                table: "Venues",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(9,6)",
                oldPrecision: 9,
                oldScale: 6,
                oldComment: "Geographic latitude of the venue");

            migrationBuilder.AlterColumn<bool>(
                name: "IsDeleted",
                table: "Venues",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldComment: "Soft-delete flag indicating whether the venue has been deleted");

            migrationBuilder.AlterColumn<DateOnly>(
                name: "Date",
                table: "Venues",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldComment: "Date of the event held at the venue");

            migrationBuilder.AlterColumn<TimeOnly>(
                name: "ClosesAt",
                table: "Venues",
                type: "time",
                nullable: false,
                oldClrType: typeof(TimeOnly),
                oldType: "time",
                oldComment: "Time the venue closes");

            migrationBuilder.AlterColumn<string>(
                name: "City",
                table: "Venues",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60,
                oldComment: "City in which the venue is located");

            migrationBuilder.AlterColumn<string>(
                name: "Address",
                table: "Venues",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(150)",
                oldMaxLength: 150,
                oldComment: "Street address of the venue");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Venues",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Unique identifier of the venue");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Sports",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40,
                oldComment: "Name of the sport");

            migrationBuilder.AlterColumn<int>(
                name: "Icon",
                table: "Sports",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Icon used to visually represent the sport");

            migrationBuilder.AlterColumn<int>(
                name: "DefaultMinPlayers",
                table: "Sports",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Default minimum number of players for a match of this sport");

            migrationBuilder.AlterColumn<int>(
                name: "DefaultMaxPlayers",
                table: "Sports",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Default maximum number of players for a match of this sport");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Sports",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Unique identifier of the sport");

            migrationBuilder.AlterColumn<int>(
                name: "SkillLevel",
                table: "SportPreferences",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Skill level of the user in the preferred sport");

            migrationBuilder.AlterColumn<Guid>(
                name: "SportId",
                table: "SportPreferences",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the preferred sport");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "SportPreferences",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the user who owns the preference");

            migrationBuilder.AlterColumn<int>(
                name: "Score",
                table: "PlayerRatings",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Numeric score given to the rated user");

            migrationBuilder.AlterColumn<bool>(
                name: "IsHidden",
                table: "PlayerRatings",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldComment: "Indicates whether the rating is hidden from public view");

            migrationBuilder.AlterColumn<string>(
                name: "Comment",
                table: "PlayerRatings",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300,
                oldNullable: true,
                oldComment: "Optional text comment accompanying the rating");

            migrationBuilder.AlterColumn<Guid>(
                name: "RatedUserId",
                table: "PlayerRatings",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the user who received the rating");

            migrationBuilder.AlterColumn<Guid>(
                name: "RaterId",
                table: "PlayerRatings",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the user who gave the rating");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "PlayerRatings",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the match the rating was given for");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the user receiving the notification");

            migrationBuilder.AlterColumn<int>(
                name: "Type",
                table: "Notifications",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Type of the notification");

            migrationBuilder.AlterColumn<string>(
                name: "Message",
                table: "Notifications",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300,
                oldComment: "Text content of the notification");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldNullable: true,
                oldComment: "Optional identifier of the match the notification relates to");

            migrationBuilder.AlterColumn<bool>(
                name: "IsRead",
                table: "Notifications",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldComment: "Indicates whether the user has read the notification");

            migrationBuilder.AlterColumn<DateTime>(
                name: "CreatedOn",
                table: "Notifications",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldComment: "Date and time the notification was created");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Unique identifier of the notification");

            migrationBuilder.AlterColumn<DateTime>(
                name: "StatusChangedOn",
                table: "MatchParticipants",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldComment: "Date and time the participation status last changed");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "MatchParticipants",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Current status of the participation");

            migrationBuilder.AlterColumn<DateTime>(
                name: "JoinedOn",
                table: "MatchParticipants",
                type: "datetime2",
                nullable: false,
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldComment: "Date and time the user joined the match");

            migrationBuilder.AlterColumn<bool>(
                name: "IsLateCancel",
                table: "MatchParticipants",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldComment: "Indicates whether the user cancelled too close to the start of the match");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "MatchParticipants",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the participating user");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "MatchParticipants",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the match");

            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "Matches",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80,
                oldComment: "Title of the match");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "Matches",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Current status of the match");

            migrationBuilder.AlterColumn<byte[]>(
                name: "RowVersion",
                table: "Matches",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                oldClrType: typeof(byte[]),
                oldType: "rowversion",
                oldRowVersion: true,
                oldComment: "Concurrency token used for optimistic concurrency control");

            migrationBuilder.AlterColumn<decimal>(
                name: "PricePerPlayer",
                table: "Matches",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(10,2)",
                oldPrecision: 10,
                oldScale: 2,
                oldComment: "Price each player pays to participate in the match");

            migrationBuilder.AlterColumn<Guid>(
                name: "OrganiserId",
                table: "Matches",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the user who organises the match");

            migrationBuilder.AlterColumn<int>(
                name: "MinSkill",
                table: "Matches",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Minimum skill level required to join the match");

            migrationBuilder.AlterColumn<int>(
                name: "MinPlayers",
                table: "Matches",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Minimum number of players required for the match to take place");

            migrationBuilder.AlterColumn<int>(
                name: "MaxSkill",
                table: "Matches",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Maximum skill level allowed to join the match");

            migrationBuilder.AlterColumn<int>(
                name: "MaxPlayers",
                table: "Matches",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Maximum number of players allowed to join the match");

            migrationBuilder.AlterColumn<bool>(
                name: "IsDeleted",
                table: "Matches",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldComment: "Soft-delete flag indicating whether the match has been deleted");

            migrationBuilder.AlterColumn<int>(
                name: "DurationMinutes",
                table: "Matches",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Duration of the match in minutes");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Matches",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true,
                oldComment: "Optional description of the match");

            migrationBuilder.AlterColumn<string>(
                name: "CancelReason",
                table: "Matches",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true,
                oldComment: "Optional reason given when the match was cancelled");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Matches",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Unique identifier of the match");

            migrationBuilder.AlterColumn<Guid>(
                name: "VenueId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the venue where the event takes place");

            migrationBuilder.AlterColumn<Guid>(
                name: "CourtId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the court where the event takes place");

            migrationBuilder.AlterColumn<Guid>(
                name: "SportId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the sport being played");

            migrationBuilder.AlterColumn<Guid>(
                name: "MatchId",
                table: "Events",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the match this event belongs to");

            migrationBuilder.AlterColumn<Guid>(
                name: "SportId",
                table: "CourtSports",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the sport");

            migrationBuilder.AlterColumn<Guid>(
                name: "CourtId",
                table: "CourtSports",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Identifier of the court");

            migrationBuilder.AlterColumn<int>(
                name: "Surface",
                table: "Courts",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Type of playing surface of the court");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Courts",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40,
                oldComment: "Name of the court");

            migrationBuilder.AlterColumn<decimal>(
                name: "HourlyPrice",
                table: "Courts",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "decimal(10,2)",
                oldPrecision: 10,
                oldScale: 2,
                oldComment: "Price for renting the court for one hour");

            migrationBuilder.AlterColumn<int>(
                name: "Capacity",
                table: "Courts",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Maximum number of people the court can accommodate");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "Courts",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Unique identifier of the court");

            migrationBuilder.AlterColumn<int>(
                name: "ReliabilityScore",
                table: "AspNetUsers",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true,
                oldComment: "Optional reliability score of the member");

            migrationBuilder.AlterColumn<int>(
                name: "MatchesPlayed",
                table: "AspNetUsers",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldComment: "Total number of matches the member has played");

            migrationBuilder.AlterColumn<bool>(
                name: "IsActive",
                table: "AspNetUsers",
                type: "bit",
                nullable: false,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldComment: "Indicates whether the member account is active");

            migrationBuilder.AlterColumn<string>(
                name: "DisplayName",
                table: "AspNetUsers",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40,
                oldComment: "Public display name of the member");

            migrationBuilder.AlterColumn<string>(
                name: "City",
                table: "AspNetUsers",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(60)",
                oldMaxLength: 60,
                oldComment: "City in which the member lives or plays");

            migrationBuilder.AlterColumn<Guid>(
                name: "Id",
                table: "AspNetUsers",
                type: "uniqueidentifier",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uniqueidentifier",
                oldComment: "Unique identifier of the user");
        }
    }
}
