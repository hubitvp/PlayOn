namespace PlayOn.Services.Constants
{
    /// <summary>
    /// Delay settings for retrying conflicting database transactions.
    /// </summary>
    public static class RetryPolicy
    {

        /// <summary>
        /// The maximum number of retries after a concurrency or transient transaction conflict.
        /// </summary>
        public const int MaxConcurrencyRetries = 5;

        /// <summary>
        /// Smallest base delay before a retry.
        /// </summary>
        public const int JitterMinMilliseconds = 10;

        /// <summary>
        /// Exclusive upper bound of the base delay before a retry.
        /// </summary>
        public const int JitterMaxMillisecondsExclusive = 35;
    }
}
