using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using PlayOn.Data;
using PlayOn.Web;
using PlayOn.Web.Tests.Substitutes;

public sealed class PlayOnWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection connection =
        new("Data Source=:memory:;Foreign Keys=True");

    public PlayOnWebApplicationFactory()
    {
        connection.Open();
    }

    public async Task EnsureDatabaseCreatedAsync()
    {
        var options = new DbContextOptionsBuilder<PlayOnDbContextExtended>()
            .UseSqlite(connection)
            .Options;

        await using var db = new PlayOnDbContextExtended(options);
        await db.Database.EnsureCreatedAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var contentRoot = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "../../../../PlayOn.Web"));

        builder.UseContentRoot(contentRoot);
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<PlayOnDbContext>();
            services.RemoveAll<DbContextOptions<PlayOnDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<PlayOnDbContext>>();

            services.AddDbContext<PlayOnDbContextExtended>(options =>
            {
                options.UseSqlite(connection);
            });

            services.AddScoped<PlayOnDbContext>(sp =>
                sp.GetRequiredService<PlayOnDbContextExtended>());

            services.AddAuthentication(options =>
            {
                options.DefaultScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultAuthenticateScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = TestAuthenticationHandler.SchemeName;
            })
            .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                TestAuthenticationHandler.SchemeName,
                _ => { });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            connection.Dispose();
        }
    }
}
