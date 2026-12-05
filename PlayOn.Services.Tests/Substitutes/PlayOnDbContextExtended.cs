using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using PlayOn.Data;
using PlayOn.Data.Models;

namespace PlayOn.Services.Tests.Substitutes
{
    /// <summary>Provides tests for PlayOnDbContextExtended.</summary>
    public class PlayOnDbContextExtended : PlayOnDbContext
    {
        /// <summary>Initializes a new instance of PlayOnDbContextExtended.</summary>
        public PlayOnDbContextExtended(DbContextOptions<PlayOnDbContextExtended> options)
            : base(ConvertOptions(options))
        {
        }

        private static DbContextOptions<PlayOnDbContext>
            ConvertOptions(
                DbContextOptions<PlayOnDbContextExtended> options)
        {
            var builder = new DbContextOptionsBuilder<PlayOnDbContext>();

            foreach (var extension in options.Extensions)
            {
                ((IDbContextOptionsBuilderInfrastructure)builder)
                    .AddOrUpdateExtension(extension);
            }

            return builder.Options;
        }
        /// <summary>Verifies OnModelCreating behavior.</summary>
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            if (Database.IsSqlite())
            {
                modelBuilder.Entity<Match>()
                    .Property(x => x.RowVersion)
                    .IsConcurrencyToken()
                    .ValueGeneratedNever();
            }
        }

    }
}
