using Microsoft.Extensions.Options;

namespace PlayOn.Web.Clock
{

    /// <summary>
    /// A <see cref="TimeProvider"/> whose current time can be frozen, shifted and advanced while
    /// the application runs. It lets a development environment simulate a specific date (for
    /// example to test match deadlines) while production uses the real system clock. All state
    /// changes are synchronised with a lock.
    /// </summary>
    public sealed class AppTimeProvider : TimeProvider
    {
        /// <summary>Unique key that identifies the application time provider.</summary>
        public const string ServiceKey = "6defcfbb-0570-4750-ab9f-cffb0221952e";

        private readonly TimeProvider realTimeProvider;
        private readonly ClockOptions initial;
        private readonly TimeZoneInfo timeZoneInfo;
        private readonly object lockObject = new();

        private TimeSpan offset;
        private DateTimeOffset? frozenUtc;

        /// <summary>
        /// Initializes the provider from the configured <see cref="ClockOptions"/>, using the real
        /// system clock as the time source.
        /// </summary>
        public AppTimeProvider(IOptions<ClockOptions> options)
            : this(options.Value, System)
        {
        }

        /// <summary>
        /// Initializes the provider with an explicit source of real time, which allows the system
        /// clock to be substituted (for example in tests).
        /// </summary>
        internal AppTimeProvider(ClockOptions options, TimeProvider realTime)
        {
            initial = options;
            realTimeProvider = realTime;
            timeZoneInfo = string.IsNullOrWhiteSpace(options.TimeZoneId)
                ? TimeZoneInfo.Local
                : TimeZoneInfo.FindSystemTimeZoneById(options.TimeZoneId);

            ApplyInitial();
        }

        /// <summary>
        /// Gets the current UTC time: the frozen instant when the clock is frozen, otherwise real
        /// time plus the current offset.
        /// </summary>
        public override DateTimeOffset GetUtcNow()
        {
            lock (lockObject)
            {
                return frozenUtc ?? realTimeProvider.GetUtcNow() + offset;
            }
        }

        /// <summary>
        /// Gets the time zone from <see cref="ClockOptions.TimeZoneId"/>, or the server's local
        /// time zone when none is configured.
        /// </summary>
        public override TimeZoneInfo LocalTimeZone => timeZoneInfo;


        /// <summary>Gets a value indicating whether the clock is currently frozen.</summary>
        public bool IsFrozen
        {
            get
            {
                lock (lockObject)
                {
                    return frozenUtc.HasValue;
                }
            }
        }


        /// <summary>
        /// Sets the current time to the given instant. A frozen clock stays frozen at the new
        /// value; a running clock keeps ticking from it.
        /// </summary>
        public void SetNow(DateTimeOffset value)
        {
            lock (lockObject)
            {
                if (frozenUtc.HasValue)
                    frozenUtc = value.ToUniversalTime();
                else
                    offset = value.ToUniversalTime() - realTimeProvider.GetUtcNow();
            }
        }

        /// <summary>
        /// Sets the current time from a wall-clock value that is interpreted in the configured time
        /// zone.
        /// </summary>
        public void SetLocal(DateTime wallClock)
        {
            var unspecified = DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified);
            var utc = TimeZoneInfo.ConvertTimeToUtc(unspecified, timeZoneInfo);
            SetNow(new DateTimeOffset(utc, TimeSpan.Zero));
        }

        /// <summary>
        /// Moves the clock forward by the given amount (backwards for a negative value).
        /// </summary>
        public void Advance(TimeSpan delta)
        {
            lock (lockObject)
            {
                if (frozenUtc.HasValue)
                    frozenUtc += delta;
                else
                    offset += delta;
            }
        }

        /// <summary>
        /// Freezes the clock at the current instant. Has no effect when the clock is already
        /// frozen.
        /// </summary>
        public void Freeze()
        {
            lock (lockObject)
            {
                frozenUtc ??= realTimeProvider.GetUtcNow() + offset;
            }
        }

        /// <summary>
        /// Unfreezes the clock so that it continues ticking from the instant at which it was
        /// frozen.
        /// </summary>
        public void Resume()
        {
            lock (lockObject)
            {
                if (frozenUtc.HasValue)
                {
                    offset = frozenUtc.Value - realTimeProvider.GetUtcNow();
                    frozenUtc = null;
                }
            }
        }

        /// <summary>
        /// Restores the clock to the state defined by <see cref="ClockOptions"/>.
        /// </summary>
        public void Reset()
        {
            lock (lockObject)
            {
                ApplyInitial();
            }
        }

        /// <summary>
        /// Applies the configured mode: <c>System</c> uses real time, <c>Fixed</c> freezes the
        /// clock at <c>StartAt</c> and <c>Offset</c> starts at <c>StartAt</c> and keeps ticking.
        /// Throws <see cref="InvalidOperationException"/> when <c>StartAt</c> is missing for the
        /// last two modes.
        /// </summary>
        private void ApplyInitial()
        {
            offset = TimeSpan.Zero;
            frozenUtc = null;

            if (initial.Mode == ClockMode.System)
            {
                return;
            }
            if (initial.StartAt is null)
            {
                throw new InvalidOperationException("Clock:StartAt is required when Clock:Mode is Fixed or Offset.");
            }
            var wall = DateTime.SpecifyKind(initial.StartAt.Value, DateTimeKind.Unspecified);
            var start = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(wall, timeZoneInfo), TimeSpan.Zero);

            if (initial.Mode == ClockMode.Fixed)
            {
                frozenUtc = start;
            }
            else
            {
                offset = start - realTimeProvider.GetUtcNow();
            }
        }
    }
}

