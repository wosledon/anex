// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to accept SQLite's exponent notation for small decimal aggregates (2026-12-31).

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Anex.Infrastructure.Persistence;

public interface IDatabaseProvider
{
    string Name { get; }

    bool IsSqlite { get; }

    void ConfigureOptions(DbContextOptionsBuilder options, string connectionString);

    void ConfigureModel(ModelBuilder modelBuilder);

    Task ApplyOperationalSetupAsync(AnexDbContext context, CancellationToken cancellationToken = default);

    IExecutionStrategy CreateExecutionStrategy(AnexDbContext context);
}

public sealed class SqliteDatabaseProvider : IDatabaseProvider
{
    public string Name => "Sqlite";
    public bool IsSqlite => true;

    public void ConfigureOptions(DbContextOptionsBuilder options, string connectionString) =>
        options.UseSqlite(connectionString, sqlite => sqlite.MigrationsHistoryTable("__EFMigrationsHistory"));

    public void ConfigureModel(ModelBuilder modelBuilder)
    {
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties()))
        {
            if (property.ClrType == typeof(decimal))
            {
                property.SetValueConverter(new DecimalStringConverter());
                property.SetColumnType("TEXT");
            }
            else if (property.ClrType == typeof(decimal?))
            {
                property.SetValueConverter(new NullableDecimalStringConverter());
                property.SetColumnType("TEXT");
            }
            else if (property.ClrType == typeof(DateTimeOffset))
            {
                property.SetValueConverter(new DateTimeOffsetTicksConverter());
                property.SetColumnType("INTEGER");
            }
            else if (property.ClrType == typeof(DateTimeOffset?))
            {
                property.SetValueConverter(new NullableDateTimeOffsetTicksConverter());
                property.SetColumnType("INTEGER");
            }
        }
    }

    public async Task ApplyOperationalSetupAsync(AnexDbContext context, CancellationToken cancellationToken = default)
    {
        await context.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);
        await context.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=ON;", cancellationToken);
        await context.Database.ExecuteSqlRawAsync("PRAGMA busy_timeout=5000;", cancellationToken);
    }

    public IExecutionStrategy CreateExecutionStrategy(AnexDbContext context) =>
        context.Database.CreateExecutionStrategy();
}

public sealed class PostgresDatabaseProvider : IDatabaseProvider
{
    public string Name => "Postgres";
    public bool IsSqlite => false;

    public void ConfigureOptions(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory"));

    public void ConfigureModel(ModelBuilder modelBuilder)
    {
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                     .Where(p => p.Name.EndsWith("Json", StringComparison.Ordinal) && p.ClrType == typeof(string)))
        {
            property.SetColumnType("jsonb");
        }
    }

    public async Task ApplyOperationalSetupAsync(AnexDbContext context, CancellationToken cancellationToken = default)
    {
        await context.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS pg_trgm;", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS ix_auditlogs_metadata_fulltext ON \"AuditLogs\" USING gin (to_tsvector('simple', COALESCE(\"MetadataJson\"::text, '')));", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS ix_usageevents_payload_fulltext ON \"UsageEvents\" USING gin (to_tsvector('simple', COALESCE(\"PayloadJson\"::text, '')));", cancellationToken);
        await context.Database.ExecuteSqlRawAsync(
            "CREATE TABLE IF NOT EXISTS \"AuditArchivePartitions\" (\"Id\" uuid NOT NULL, \"ArchiveDate\" date NOT NULL, \"PayloadHash\" text NOT NULL, PRIMARY KEY (\"Id\", \"ArchiveDate\")) PARTITION BY RANGE (\"ArchiveDate\");", cancellationToken);
        var currentYear = DateTimeOffset.UtcNow.Year;
#pragma warning disable EF1002 // Partition identifiers and ISO dates are generated constants, not user input.
        foreach (var table in new[] { "UsageEvents", "AuditLogs", "AuditArchivePartitions" })
        {
            for (var year = currentYear - 1; year <= currentYear + 2; year++)
            {
                for (var month = 1; month <= 12; month++)
                {
                    var start = new DateOnly(year, month, 1);
                    var end = month == 12 ? new DateOnly(year + 1, 1, 1) : new DateOnly(year, month + 1, 1);
                    await context.Database.ExecuteSqlRawAsync(
                        $"CREATE TABLE IF NOT EXISTS \"{table}_{year}_{month:00}\" PARTITION OF \"{table}\" FOR VALUES FROM ('{start:yyyy-MM-dd}') TO ('{end:yyyy-MM-dd}');", cancellationToken);
                }
            }

            if (table != "AuditArchivePartitions")
            {
                await context.Database.ExecuteSqlRawAsync(
                    $"CREATE TABLE IF NOT EXISTS \"{table}_default\" PARTITION OF \"{table}\" DEFAULT;", cancellationToken);
            }
        }
#pragma warning restore EF1002
    }

    public IExecutionStrategy CreateExecutionStrategy(AnexDbContext context) =>
        context.Database.CreateExecutionStrategy();
}

public sealed class DecimalStringConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, string>
{
    public DecimalStringConverter() : base(
        value => value.ToString(CultureInfo.InvariantCulture),
        value => decimal.Parse(value, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture))
    {
    }
}

public sealed class NullableDecimalStringConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal?, string>
{
    public NullableDecimalStringConverter() : base(
        value => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : null!,
        value => string.IsNullOrEmpty(value) ? null : decimal.Parse(value, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture))
    {
    }
}

public sealed class DateTimeOffsetTicksConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>
{
    public DateTimeOffsetTicksConverter() : base(value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero))
    {
    }
}

public sealed class NullableDateTimeOffsetTicksConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset?, long>
{
    public NullableDateTimeOffsetTicksConverter() : base(
        value => value.HasValue ? value.Value.UtcTicks : 0,
        value => value == 0 ? null : new DateTimeOffset(value, TimeSpan.Zero))
    {
    }
}
