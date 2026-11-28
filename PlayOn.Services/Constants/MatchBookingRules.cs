namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Rules about when a match can be booked or changed.
    /// </summary>
    public static class MatchBookingRules
    {
        /// <summary>
        /// Number of days from today during which a slot cannot be booked and a match is time locked.
        /// </summary>
        public const int MinDaysAhead = 3;
    }
}
