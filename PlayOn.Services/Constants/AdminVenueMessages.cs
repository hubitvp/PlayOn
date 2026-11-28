namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Messages used by the administrator venue service.
    /// </summary>
    public static class AdminVenueMessages
    {
        /// <summary>
        /// The venue already has a slot at that date and time.
        /// </summary>
        public const string SlotExists = "This slot already exists for this venue.";

        /// <summary>
        /// The slot is deleted and must be restored first.
        /// </summary>
        public const string RestoreBeforeEditing = "Restore the slot before editing it.";

        /// <summary>
        /// The slot has a booked match.
        /// </summary>
        public const string BookedCannotChange =
            "A match is booked on this slot, so its date and start time cannot be changed.";

        /// <summary>
        /// The slot has a booked match.
        /// </summary>
        public const string BookedCannotDelete = "A match is booked on this slot, so it cannot be deleted.";
    }
}
