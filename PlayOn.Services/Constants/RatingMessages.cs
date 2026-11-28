namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the rating service.
    /// </summary>
    public static class RatingMessages
    {
        /// <summary>
        /// No rating entries were submitted.
        /// </summary>
        public const string NothingToRate = "Rate at least one player.";

        /// <summary>
        /// Rating was requested before the match was completed.
        /// </summary>
        public const string MatchNotCompleted = "You can rate players after the match is completed.";

        /// <summary>
        /// The rated player is invalid, duplicated or not in the match.
        /// </summary>
        public const string PlayerNotRatable = "This player cannot be rated for this match.";

        /// <summary>
        /// Format with the minimum and maximum score.
        /// </summary>
        public const string ScoreRangeFormat = "The score must be between {0} and {1}.";

        /// <summary>
        /// Format with the maximum comment length.
        /// </summary>
        public const string CommentMaxLengthFormat = "The comment can have at most {0} characters.";

        /// <summary>
        /// Format with the match title.
        /// </summary>
        public const string ReceivedNotificationFormat = "You received a new rating after \"{0}\".";
    }
}
