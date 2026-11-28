namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the administrator sport service.
    /// </summary>
    public static class AdminSportMessages
    {
        /// <summary>
        /// Another sport has the same name.
        /// </summary>
        public const string DuplicateName = "A sport with this name already exists.";

        /// <summary>
        /// The sport has dependent data.
        /// </summary>
        public const string InUse =
            "This sport is used by courts, matches or player preferences and cannot be deleted.";
    }
}
