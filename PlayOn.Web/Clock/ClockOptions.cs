namespace PlayOn.Web.Clock
{

    /// <summary>
    /// Configuration options of the application clock, bound from the "Clock" section of the app
    /// settings.
    /// </summary>
    public sealed class ClockOptions
    {
        /// <summary>
        /// How the clock behaves. Defaults to <see cref="ClockMode.System"/> (real time).
        /// </summary>
        public ClockMode Mode { get; set; } = ClockMode.System;

        /// <summary>Wall-clock time in the clock's time zone, e.g. "2026-10-01T07:00:00".</summary>
        public DateTime? StartAt { get; set; }

        /// <summary>Optional TimeZoneInfo id. Null = server local time zone.</summary>
        public string? TimeZoneId { get; set; }

    }
}
