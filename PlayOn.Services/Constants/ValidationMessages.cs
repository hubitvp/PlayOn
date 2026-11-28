namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Validation messages shared by several services.
    /// </summary>
    public static class ValidationMessages
    {
        /// <summary>
        /// The selected sport does not exist.
        /// </summary>
        public const string InvalidSport = "Select a valid sport.";

        /// <summary>
        /// The selected skill level is not defined.
        /// </summary>
        public const string InvalidSkillLevel = "Select a valid skill level.";

        /// <summary>
        /// The selected status filter is not defined.
        /// </summary>
        public const string InvalidStatusFilter = "Select a valid status filter.";

        /// <summary>
        /// The chosen date is earlier than today.
        /// </summary>
        public const string DateInPast = "The date cannot be in the past.";
    }
}
