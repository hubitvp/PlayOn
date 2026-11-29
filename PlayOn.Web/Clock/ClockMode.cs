namespace PlayOn.Web.Clock
{

    /// <summary>Determines how <see cref="AppTimeProvider"/> produces the current time.</summary>
    public enum ClockMode
    {
        /// <summary>Real time.</summary>
        System,

        /// <summary>Frozen at StartAt until you advance / resume it.</summary>
        Fixed,

        /// <summary>Starts at StartAt, then keeps ticking like a real clock.</summary>
        Offset
    }
}
