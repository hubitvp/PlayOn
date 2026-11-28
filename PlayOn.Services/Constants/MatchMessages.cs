namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the match service.
    /// </summary>
    public static class MatchMessages
    {
        /// <summary>
        /// The selected court does not exist.
        /// </summary>
        public const string InvalidCourt = "Select a valid court.";

        /// <summary>
        /// The court does not support the selected sport.
        /// </summary>
        public const string CourtSportMismatch = "This court cannot be used for the selected sport.";

        /// <summary>
        /// The selected venue slot does not exist or was removed.
        /// </summary>
        public const string InvalidSlot = "Select a valid date and time slot.";

        /// <summary>
        /// The slot already has a match.
        /// </summary>
        public const string SlotTaken = "This slot is already taken.";

        /// <summary>
        /// The slot is within the booking lock period or has passed.
        /// </summary>
        public const string SlotTooCloseOrPast = "This slot is too close or in the past.";

        /// <summary>
        /// Another booking claimed the slot while the match was being saved.
        /// </summary>
        public const string SlotJustTaken = "This slot was just taken by another booking.";

        /// <summary>
        /// The match is no longer open for changes.
        /// </summary>
        public const string NotChangeable =
            "This match is cancelled, finished or already started, so it can no longer be changed.";

        /// <summary>
        /// Format with the court capacity.
        /// </summary>
        public const string CourtCapacityFormat = "This court fits at most {0} players.";

        /// <summary>
        /// Format with the number of joined players.
        /// </summary>
        public const string MaxPlayersBelowJoinedFormat =
            "{0} players have already joined, so the maximum cannot be lower.";

        /// <summary>
        /// Format with the match title and the cancellation reason.
        /// </summary>
        public const string CancelledNotificationFormat = "\"{0}\" was cancelled: {1}";
    }
}
