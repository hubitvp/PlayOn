namespace PlayOn.Common.Extensions
{
    public static class TimeProviderExtension
    {
        public static DateTime GetLocalDateTime(this TimeProvider timeProvider)
        {
            return timeProvider.GetLocalNow().LocalDateTime;
        }

    }
}
