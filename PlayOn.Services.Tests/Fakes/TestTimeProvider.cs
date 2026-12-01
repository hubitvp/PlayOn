using Microsoft.Extensions.Time.Testing;

namespace PlayOn.Services.Tests.Fakes
{
    public sealed class TestTimeProvider : FakeTimeProvider
    {
        public static readonly DateTime DefaultLocalNow =
            new(2030, 6, 14, 12, 0, 0, DateTimeKind.Unspecified);

        public TestTimeProvider() : this(DefaultLocalNow)
        {
        }

        public TestTimeProvider(DateTime localNow)
        {
            SetLocalNow(localNow);
        }

        public DateTime LocalNow => GetLocalNow().DateTime;

        public DateOnly Today => DateOnly.FromDateTime(LocalNow);

        public void SetLocalNow(DateTime localNow)
        {
            localNow = DateTime.SpecifyKind(localNow, DateTimeKind.Unspecified);

            var utc = TimeZoneInfo.ConvertTimeToUtc(localNow, TimeZoneInfo.Local);

            SetUtcNow(new DateTimeOffset(utc, TimeSpan.Zero));
        }
    }
}