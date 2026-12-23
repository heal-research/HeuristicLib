using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql;

namespace HEAL.HeuristicLib.Server;

/// <summary>Everything that the server remembers. The server keeps nothing else, so it can restart or run several times.</summary>
public sealed class RunDatabase(DbContextOptions<RunDatabase> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<StoredRun> Runs => Set<StoredRun>();

    public DbSet<StoredBatch> Batches => Set<StoredBatch>();

    public DbSet<StoredDocument> Documents => Set<StoredDocument>();

    public DbSet<StoredRows> Rows => Set<StoredRows>();

    public DbSet<StoredValue> Values => Set<StoredValue>();

    public DbSet<StoredChange> Changes => Set<StoredChange>();

    public DbSet<StoredImage> Images => Set<StoredImage>();

    public DbSet<StoredIdentity> Identities => Set<StoredIdentity>();

    /// <summary>The keys that protect the cookies of signed-in users.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcConverter>();
        configurationBuilder.Properties<string>().HaveConversion<TextConverter>();
        // Readable in SQL queries, and safe when a later version adds a value.
        configurationBuilder.Properties<RunStatus>().HaveConversion<string>();
        configurationBuilder.Properties<ImageStatus>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<StoredRun>(run =>
        {
            run.ToTable("runs");
            run.HasIndex(stored => stored.Status);
            run.HasIndex(stored => stored.BatchId);
            run.HasIndex(stored => new { stored.Project, stored.Id });
            run.HasOne<StoredBatch>().WithMany().HasForeignKey(stored => stored.BatchId).OnDelete(DeleteBehavior.Cascade);
            run.HasOne<StoredDocument>().WithMany().HasForeignKey(stored => stored.ConfigurationHash).OnDelete(DeleteBehavior.Restrict);
            run.HasOne<StoredDocument>().WithMany().HasForeignKey(stored => stored.DataHash).OnDelete(DeleteBehavior.Restrict);
            run.HasOne<StoredDocument>().WithMany().HasForeignKey(stored => stored.ReportHash).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<StoredBatch>(batch => batch.ToTable("batches"));
        modelBuilder.Entity<StoredDocument>(document =>
        {
            document.ToTable("documents");
            document.HasKey(stored => stored.Hash);
        });
        modelBuilder.Entity<StoredRows>(rows =>
        {
            rows.ToTable("result_rows");
            rows.HasIndex(stored => new { stored.RunId, stored.Attempt, stored.Id });
            rows.HasOne<StoredRun>().WithMany().HasForeignKey(stored => stored.RunId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<StoredValue>(value =>
        {
            value.ToTable("result_values");
            value.HasKey(stored => new { stored.RunId, stored.Name });
            value.HasOne<StoredRun>().WithMany().HasForeignKey(stored => stored.RunId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<StoredChange>(change =>
        {
            change.ToTable("run_changes");
            change.HasIndex(stored => stored.RunId);
            change.HasOne<StoredRun>().WithMany().HasForeignKey(stored => stored.RunId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<StoredImage>(image => image.ToTable("images"));
        modelBuilder.Entity<StoredIdentity>(identity =>
        {
            identity.ToTable("server_identity");
            identity.Property(stored => stored.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<DataProtectionKey>(key => key.ToTable("cookie_keys"));

        // Lower case names need no quotes in SQL.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
            property.SetColumnName(JsonNamingPolicy.SnakeCaseLower.ConvertName(property.Name));
    }

    // SQLite returns times without their kind.
    private sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(
        value => value, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    // PostgreSQL refuses a few characters that a program can print, and the message of one run must not stop the server.
    private sealed class TextConverter() : ValueConverter<string, string>(value => Clean(value), value => value)
    {
        private static string Clean(string value)
        {
            var text = value.Contains('\0') ? value.Replace("\0", "") : value;
            // Half a character, such as an emoji that a limit cut in two, becomes the sign for an unknown one.
            return text.AsSpan().ContainsAnyInRange('\uD800', '\uDFFF') ? Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(text)) : text;
        }
    }
}

/// <summary>Opens the database that the settings name.</summary>
public static class RunDatabaseSetup
{
    private const int IdentityRow = 1;
    private const long PreparationLock = 4_835_532_454;

    public static IServiceCollection AddRunDatabase(this IServiceCollection services, DatabaseOptions options)
    {
        return services.AddPooledDbContextFactory<RunDatabase>(builder =>
        {
            if (options.Provider == DatabaseProvider.Postgres)
                builder.UseNpgsql(PostgresConnection(options));
            else
                builder.UseSqlite(options.ConnectionString ?? $"Data Source={DefaultFile()}").AddInterceptors(new SqliteSettings());
        });
    }

    /// <summary>Creates the tables of an empty database.</summary>
    /// <returns>The name that tells the programs of this server apart from those of others.</returns>
    /// <exception cref="InvalidOperationException">The database has the tables of another version.</exception>
    public static async Task<string> PrepareAsync(this IDbContextFactory<RunDatabase> factory, CancellationToken cancellationToken)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        // Holds one connection, because the lock belongs to it.
        await database.Database.OpenConnectionAsync(cancellationToken);
        if (database.Database.IsNpgsql())
            // Replicas that start together prepare the database one after the other. The lock ends with the connection.
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_lock({PreparationLock})", cancellationToken);
        await database.Database.EnsureCreatedAsync(cancellationToken);
        if (database.Database.IsSqlite())
            // Clients can read while a run writes.
            await database.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL", cancellationToken);

        if (await database.Identities.FindAsync([IdentityRow], cancellationToken) is not StoredIdentity identity)
        {
            identity = new StoredIdentity { Id = IdentityRow, Name = Guid.NewGuid().ToString("N")[..8], Tables = DescribeTables(database.Model) };
            database.Identities.Add(identity);
            await database.SaveChangesAsync(cancellationToken);
        }
        if (database.Database.IsNpgsql())
            await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_unlock({PreparationLock})", cancellationToken);
        return identity.Tables == DescribeTables(database.Model)
            ? identity.Name
            : throw new InvalidOperationException("The database belongs to another version of the server, which cannot change its tables. Use an empty database.");
    }

    private static string DescribeTables(IModel model)
    {
        var columns = model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties().Select(column => $"{entity.GetTableName()}.{column.GetColumnName()} {column.GetColumnType()} {column.IsNullable}"))
            .Order(StringComparer.Ordinal);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', columns))));
    }

    // SQLite writes one change after the other. These settings make each of them short.
    private sealed class SqliteSettings : DbConnectionInterceptor
    {
        // A change waits a few milliseconds for the one before, instead of the 150 of the driver. After a power failure the last
        // changes can be missing, but the file is intact.
        private const string Settings = "PRAGMA busy_timeout = 5000; PRAGMA synchronous = NORMAL;";

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            using var command = connection.CreateCommand();
            command.CommandText = Settings;
            command.ExecuteNonQuery();
        }

        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = Settings;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static string PostgresConnection(DatabaseOptions options)
    {
        var connection = options.ConnectionString ?? throw new InvalidOperationException("PostgreSQL requires 'Database:ConnectionString'.");
        return new NpgsqlConnectionStringBuilder(connection) { MaxPoolSize = options.Connections }.ConnectionString;
    }

    private static string DefaultFile()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "HeuristicLib");
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, "runs.db");
    }
}
