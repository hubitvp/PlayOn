using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PlayOn.Data;
using PlayOn.Data.Models;
using PlayOn.Data.Seeding;
using PlayOn.Web.Extensions;
using PlayOn.Web.Security;

namespace PlayOn.Web
{
    /// <summary>Entry point and composition root of the PlayOn web application.</summary>
    public class Program
    {
        /// <summary>
        /// Configures the database, Identity, MVC and cookie settings and the application services,
        /// applies pending migrations, builds the request pipeline with its routes and runs the
        /// application.
        /// </summary>
        /// <param name="args">Command-line arguments passed to the application host.</param>
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.

            // Resolve the primary SQL Server connection string before registering EF Core services.
            string connectionStringName = "PlayOnDbContext";

            var connectionString = builder.Configuration.GetConnectionString(connectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{connectionStringName}' not found.");

            // Register PlayOnDbContext and enable demo seeding only in development.
            builder.Services.AddDbContext<PlayOnDbContext>((serviceProvider, options) =>
            {
                options.UseSqlServer(connectionString);

                if (builder.Environment.IsDevelopment())
                {
                    options.UseAsyncSeeding(async (dbContext, _, ct) =>
                    {
                        using var scope = serviceProvider.CreateScope();
                        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

                        await PlayOnDataSeeder.SeedAsync(
                            (PlayOnDbContext)dbContext,
                            userManager,
                            roleManager,
                            builder.Environment,
                            cancellationToken: ct);
                    });

                    options.UseSeeding((dbContext, _) =>
                    {
                        using var scope = serviceProvider.CreateScope();
                        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

                        PlayOnDataSeeder.SeedAsync(
                            (PlayOnDbContext)dbContext,
                            userManager,
                            roleManager,
                            builder.Environment)
                        .GetAwaiter()
                        .GetResult();
                    });
                }
            });

            // Show detailed database error pages in development when EF Core operations fail.
            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            // Load and bind account lockout configuration settings.
            var lockoutSettings = builder.Configuration
                .GetSection(LockoutSettings.SectionName)
                .Get<LockoutSettings>() ?? new LockoutSettings();

            builder.Services.Configure<LockoutSettings>(
                builder.Configuration.GetSection(LockoutSettings.SectionName));

            // Configure ASP.NET Core Identity with custom roles, EF Core store, sign-in manager, and password options.
            builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
            {
                options.SignIn.RequireConfirmedAccount = false;

                options.Lockout.AllowedForNewUsers = lockoutSettings.Enabled;
                options.Lockout.MaxFailedAccessAttempts = lockoutSettings.MaxFailedAccessAttempts;
                options.Lockout.DefaultLockoutTimeSpan =
                    TimeSpan.FromMinutes(lockoutSettings.DefaultLockoutMinutes);

                builder.Configuration
                    .GetSection("Identity:Password")
                    .Bind(options.Password);
            })
                .AddRoles<ApplicationRole>()
                .AddEntityFrameworkStores<PlayOnDbContext>()
                .AddSignInManager<PlayOnSignInManager>();

            // Register MVC controllers/views and enforce anti-forgery token validation globally.
            builder.Services.AddControllersWithViews(
                options =>
                {
                    options.Filters.Add(
                        new AutoValidateAntiforgeryTokenAttribute()
                    );
                });


            // A deactivated user is signed out within this interval (the default is 30 minutes).
            builder.Services.Configure<SecurityStampValidatorOptions>(options =>
            {
                options.ValidationInterval = TimeSpan.FromMinutes(1);
            });

            builder.Services.ConfigureApplicationCookie(options =>
            {
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy =
                    CookieSecurePolicy.Always;

                options.Cookie.SameSite = SameSiteMode.Strict;

                // The cookie must use the real clock. With the simulated (fixed or shifted) clock
                // the expiry of a persistent cookie can lie in the past and users cannot sign in.
                options.TimeProvider = TimeProvider.System;
            });

            // The other Identity cookies are pinned to the real clock for the same reason.
            builder.Services.ConfigureExternalCookie(options =>
            {
                options.TimeProvider = TimeProvider.System;
            });

            builder.Services.Configure<CookieAuthenticationOptions>(
                IdentityConstants.TwoFactorRememberMeScheme,
                options => options.TimeProvider = TimeProvider.System);

            builder.Services.Configure<CookieAuthenticationOptions>(
                IdentityConstants.TwoFactorUserIdScheme,
                options => options.TimeProvider = TimeProvider.System);

            // Register localization and application-specific resource services.
            builder.Services.AddLocalResources(builder.Configuration, builder.Environment);

            var app = builder.Build();

            // Apply any pending EF Core migrations on startup.
            using (var scope = app.Services.CreateScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<PlayOnDbContext>();
                await dbContext.Database.MigrateAsync();
            }

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Error/Default");
                app.UseHsts();
            }

            // Redirect HTTP requests to HTTPS.
            app.UseHttpsRedirection();

            // Prevent missing static assets from falling through into the HTML status code error page.
            app.Use(async (context, next) =>
            {
                await next();

                if (context.Response.StatusCode == StatusCodes.Status404NotFound &&
                    !context.Response.HasStarted &&
                    IsStaticAssetPath(context.Request.Path))
                {
                    context.Response.Clear();
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                }
            });

            // Re-executes the request on the error page, which keeps the original URL and status
            // code. Only the middleware after this line runs again, so it must come before
            // UseRouting for the error page to be routed.
            app.UseStatusCodePagesWithReExecute("/Error/Index", "?statusCode={0}");

            app.UseRouting();


            app.UseAuthentication();
            app.UseAuthorization();

            // Map static web assets and bind them to area, slugged, default MVC routes, and Razor Pages.
            app.MapStaticAssets();


            app.MapControllerRoute(
                name: "areas",
                pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id:guid?}")
                .WithStaticAssets();

            app.MapControllerRoute(
                name: "with-slug",
                pattern: "{controller}/{action}/{id:guid}/{slug:regex(^[a-z0-9-]+$)}")
                .WithStaticAssets();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id:guid?}")
                .WithStaticAssets();

            app.MapRazorPages()
               .WithStaticAssets();

            await app.RunAsync();
        }

        /// <summary>
        /// Case-insensitive set of file extensions treated as static assets when checking for missing asset 404 responses.
        /// </summary>
        private static readonly HashSet<string> StaticAssetExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".css", ".js", ".mjs", ".map",
            ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".ico",
            ".woff", ".woff2", ".ttf", ".eot",
            ".json", ".xml", ".txt"
        };

        /// <summary>
        /// Determines whether the specified request path has a known static asset file extension.
        /// </summary>
        /// <param name="path">The incoming request <see cref="PathString"/> to inspect.</param>
        /// <returns><see langword="true"/> if the path extension matches a known static asset type; otherwise <see langword="false"/>.</returns>
        private static bool IsStaticAssetPath(PathString path)
        {
            var ext = Path.GetExtension(path.Value);
            return !string.IsNullOrEmpty(ext) && StaticAssetExtensions.Contains(ext);
        }
    }
}