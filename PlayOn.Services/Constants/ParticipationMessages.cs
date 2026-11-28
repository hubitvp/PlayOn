namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the participation service.
    /// </summary>
    public static class ParticipationMessages
    {

        /// <summary>
        /// Error message returned when the match is cancelled, finished or already started.
        /// </summary>
        public const string MatchClosedMessage =
            "This match is cancelled, finished or already started.";

        /// <summary>
        /// Error message returned when retries are exhausted because the match keeps changing.
        /// </summary>
        public const string ConcurrencyMessage =
            "The match changed while you were doing this. Please try again.";

        /// <summary>
        /// Error message returned when the user already has an active participation in the match.
        /// </summary>
        public const string DuplicateJoinMessage =
            "You are already part of this match.";

        /// <summary>
        /// The user previously took part in the match and cannot join again.
        /// </summary>
        public const string CannotJoinAgain = "You cannot join this match again.";

        /// <summary>
        /// The organiser tried to leave the match.
        /// </summary>
        public const string OrganiserCannotLeave = "The organiser cannot leave the match. Cancel it instead.";

        /// <summary>
        /// The user has no active participation in the match.
        /// </summary>
        public const string NotParticipant = "You are not part of this match.";

        /// <summary>
        /// The user reached the strike limit.
        /// </summary>
        public const string BlockedByStrikes =
            "You have too many late cancellations or no-shows, so you cannot join matches for now.";

        /// <summary>
        /// The user skill level is outside the match range.
        /// </summary>
        public const string SkillOutOfRange =
            "Your skill level for this sport is outside the range of this match. You can change it in your profile.";

        /// <summary>
        /// The user already has a match at the same time.
        /// </summary>
        public const string OverlappingBooking = "You are already in another match at the same time.";

        /// <summary>
        /// Format with the match title, the late cancel hours and the strike window days.
        /// </summary>
        public const string LateLeaveStrikeFormat =
            "You left \"{0}\" less than {1} hours before it started. This counts as a strike for {2} days.";

        /// <summary>
        /// Format with the match title.
        /// </summary>
        public const string MatchConfirmedFormat = "\"{0}\" is confirmed: enough players have joined.";

        /// <summary>
        /// Format with the match title.
        /// </summary>
        public const string PromotedFormat = "A spot opened up in \"{0}\" and you are now playing.";
    }
}
