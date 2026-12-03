using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PlayOn.Data;
using PlayOn.Data.RepositoryContract;
using PlayOn.Data.RepositoryImplementation;
using PlayOn.Services.Contracts;
using System.Data.Common;

namespace PlayOn.Services.Tests.Substitutes
{

    /// <summary>Provides test support for PlayOnServiceTest.</summary>
    [TestClass]
    public abstract class PlayOnServiceTest
    {
        /// <summary>Stores the configured service provider for derived test classes.</summary>
        protected ServiceProvider ServiceProvider = null!;
        private SqliteConnection sqliteConnection = null!;

        /// <summary>Provides Setup behavior.</summary>
        [TestInitialize]
        public virtual void Setup()
        {
            var services = new ServiceCollection();

            ConfigureDatabase(services);

            RegisterServices(services);

            ServiceProvider = services.BuildServiceProvider();
        }

        /// <summary>Provides ConfigureDatabase behavior.</summary>
        protected virtual void ConfigureDatabase(
            IServiceCollection services)
        {
            string connectionString = "Data Source=:memory:";

            sqliteConnection = new SqliteConnection(connectionString);

            sqliteConnection.Open();

            services.AddSingleton<DbConnection>(sqliteConnection);

            services.AddDbContext<PlayOnDbContextExtended>(
                options =>
                {
                    options.UseSqlite(sqliteConnection);
                },
                contextLifetime: ServiceLifetime.Transient,
                optionsLifetime: ServiceLifetime.Singleton);


            services.AddScoped<PlayOnDbContext>(provider =>
                provider.GetRequiredService<PlayOnDbContextExtended>());
        }

        /// <summary>Provides RegisterServices behavior.</summary>
        protected virtual void RegisterServices(
            IServiceCollection services)
        {

            services.AddTransient(typeof(IRepository<>), typeof(Repository<>));

            services.AddTransient<IHomeService, HomeService>();
            services.AddTransient<IVenueService, VenueService>();
            services.AddTransient<IMatchService, MatchService>();
            services.AddTransient<ISportService, SportService>();

            services.AddTransient<IParticipationService, ParticipationService>();
            services.AddTransient<IAttendanceService, AttendanceService>();
            services.AddTransient<IRatingService, RatingService>();
            services.AddTransient<IPlayerService, PlayerService>();
            services.AddTransient<INotificationService, NotificationService>();

            services.AddTransient<IAdminDashboardService, AdminDashboardService>();
            services.AddTransient<IAdminUserService, AdminUserService>();
            services.AddTransient<IAdminSportService, AdminSportService>();
            services.AddTransient<IAdminVenueService, AdminVenueService>();

            services.AddSingleton<TestTimeProvider>();
            services.AddSingleton<TimeProvider>(provider => provider.GetRequiredService<TestTimeProvider>());
        }

        /// <summary>Verifies Cleanup behavior.</summary>
        [TestCleanup]
        public virtual async Task Cleanup()
        {
            if (ServiceProvider != null)
            {
                await ServiceProvider.DisposeAsync();
            }
        }
    }
}
