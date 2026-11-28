namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the attendance service.
    /// </summary>
    public static class AttendanceMessages
    {
        /// <summary>
        /// Some participants have no attendance entry.
        /// </summary>
        public const string MarkEveryPlayer = "Mark attendance for every player.";

        /// <summary>
        /// A concurrency conflict happened while saving.
        /// </summary>
        public const string ConcurrentChange =
            "The match changed while you were saving. Please open the page again.";

        /// <summary>
        /// Attendance was requested for a cancelled match.
        /// </summary>
        public const string MatchCancelled = "A cancelled match has no attendance.";

        /// <summary>
        /// Attendance was already submitted.
        /// </summary>
        public const string AlreadyRecorded = "Attendance for this match was already recorded.";

        /// <summary>
        /// Attendance was requested before the match ended.
        /// </summary>
        public const string MatchNotEnded = "Attendance can be marked after the match has ended.";

        /// <summary>
        /// Format with the match title.
        /// </summary>
        public const string NoShowNotificationFormat =
            "You were marked as a no-show for \"{0}\". This counts as a strike.";
    }
}
