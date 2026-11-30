using Microsoft.AspNetCore.Mvc.DataAnnotations;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PlayOn.Data.RepositoryContract;
using PlayOn.Data.RepositoryImplementation;
using PlayOn.Services;
using PlayOn.Services.Contracts;
using PlayOn.Web.Clock;
using PlayOn.Web.DataBuilders;
using PlayOn.Web.DataBuilders.Formatting;
using PlayOn.Web.Validation;

namespace PlayOn.Web.Extensions
{
    /// <summary>Dependency injection registration helpers for the PlayOn web project.</summary>
    public static class AppExtensions
    {
        /// <summary>
        /// Registers the application's own services: the time provider, display formatter, generic
        /// repository, validation adapter provider, business services and data builders.
        /// </summary>
        public static IServiceCollection AddLocalResources(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {

            services.AddAppTimeProvider(configuration, environment);


            services.AddSingleton<IDisplayFormatter, DisplayFormatter>();

            services.AddScoped(typeof(IRepository<>), typeof(Repository<>));


            services.AddSingleton<IValidationAttributeAdapterProvider, DurationStepAttributeAdapterProvider>();

            services.AddScoped<IHomeService, HomeService>();

            services.AddScoped<IVenueService, VenueService>();

            services.AddScoped<IMatchService, MatchService>();
            services.AddScoped<ISportService, SportService>();

            services.AddScoped<IParticipationService, ParticipationService>();
            services.AddScoped<IAttendanceService, AttendanceService>();
            services.AddScoped<IRatingService, RatingService>();
            services.AddScoped<IPlayerService, PlayerService>();
            services.AddScoped<INotificationService, NotificationService>();

            services.AddScoped<IAdminDashboardService, AdminDashboardService>();
            services.AddScoped<IAdminUserService, AdminUserService>();
            services.AddScoped<IAdminSportService, AdminSportService>();
            services.AddScoped<IAdminVenueService, AdminVenueService>();

            services.AddScoped<MatchDataBuilder>();
            services.AddScoped<HomeDataBuilder>();
            services.AddScoped<VenueDataBuilder>();
            services.AddScoped<ParticipationDataBuilder>();
            services.AddScoped<RatingDataBuilder>();
            services.AddScoped<PlayerDataBuilder>();
            services.AddScoped<NotificationDataBuilder>();

            services.AddScoped<AdminDashboardDataBuilder>();
            services.AddScoped<AdminUserDataBuilder>();
            services.AddScoped<AdminSportDataBuilder>();
            services.AddScoped<AdminVenueDataBuilder>();


            return services;
        }


        /// <summary>
        /// Registers <see cref="AppTimeProvider"/> as a singleton, makes it the <see cref="TimeProvider"/>
        /// of the application and binds
        /// <see cref="ClockOptions"/> from the "Clock" configuration section. Outside the
        /// Development environment the clock mode is forced to <see cref="ClockMode.System"/>, so a
        /// fixed or shifted clock can never be used in production.
        /// </summary>
        public static IServiceCollection AddAppTimeProvider(
            this IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment environment)
        {
            services.Configure<ClockOptions>(configuration.GetSection("Clock"));

            if (!environment.IsDevelopment())
            {
                services.PostConfigure<ClockOptions>(options =>
                {
                    options.Mode = ClockMode.System;
                });
            }

            services.AddSingleton<AppTimeProvider>();

            // Anything that asks for TimeProvider gets the application clock. The authentication
            // cookies are pinned to the real system clock in Program.cs and do not use this one.
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(
                serviceProvider => serviceProvider.GetRequiredService<AppTimeProvider>()));

            return services;
        }

    }
}
