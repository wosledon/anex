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

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Anex.Infrastructure.Persistence;

public sealed class SqliteAnexDbContext(DbContextOptions<SqliteAnexDbContext> options) : AnexDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        new SqliteDatabaseProvider().ConfigureModel(modelBuilder);
    }
}

public sealed class PostgresAnexDbContext(DbContextOptions<PostgresAnexDbContext> options) : AnexDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        new PostgresDatabaseProvider().ConfigureModel(modelBuilder);
    }
}

public sealed class SqliteDesignTimeDbContextFactory : IDesignTimeDbContextFactory<SqliteAnexDbContext>
{
    public SqliteAnexDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<SqliteAnexDbContext>();
        new SqliteDatabaseProvider().ConfigureOptions(options, "Data Source=:memory:");
        return new SqliteAnexDbContext(options.Options);
    }
}

public sealed class PostgresDesignTimeDbContextFactory : IDesignTimeDbContextFactory<PostgresAnexDbContext>
{
    public PostgresAnexDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ANEX_DESIGN_POSTGRES_CONNECTION_STRING") ??
            Environment.GetEnvironmentVariable("Database__ConnectionString");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("PostgreSQL design-time migrations require ANEX_DESIGN_POSTGRES_CONNECTION_STRING or Database__ConnectionString.");
        }

        var options = new DbContextOptionsBuilder<PostgresAnexDbContext>();
        new PostgresDatabaseProvider().ConfigureOptions(options, connectionString);
        return new PostgresAnexDbContext(options.Options);
    }
}

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AnexDbContext>
{
    public AnexDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        var providerName = configuration["Database:Provider"] ?? "Sqlite";
        var connectionString = configuration["Database:ConnectionString"];
        if (providerName.Equals("Postgres", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Database:ConnectionString is required when Database:Provider=Postgres.");
        }

        connectionString ??= "Data Source=anex-dev.db";
        if (providerName.Equals("Postgres", StringComparison.OrdinalIgnoreCase))
        {
            var options = new DbContextOptionsBuilder<PostgresAnexDbContext>();
            new PostgresDatabaseProvider().ConfigureOptions(options, connectionString);
            return new PostgresAnexDbContext(options.Options);
        }

        var sqliteOptions = new DbContextOptionsBuilder<SqliteAnexDbContext>();
        new SqliteDatabaseProvider().ConfigureOptions(sqliteOptions, connectionString);
        return new SqliteAnexDbContext(sqliteOptions.Options);
    }
}

public sealed class DatabaseOptions
{
    public string Provider { get; set; } = "Sqlite";
    public string ConnectionString { get; set; } = "Data Source=anex-dev.db";
    public bool AutoMigrate { get; set; } = true;
    public bool SeedDevelopmentData { get; set; }
}

public sealed class DatabaseProviderResolver(IConfiguration configuration)
{
    public IDatabaseProvider Resolve()
    {
        var options = configuration.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();
        return options.Provider.Trim().ToLowerInvariant() switch
        {
            "sqlite" => new SqliteDatabaseProvider(),
            "postgres" or "postgresql" => new PostgresDatabaseProvider(),
            _ => throw new InvalidOperationException("Database:Provider must be Sqlite or Postgres.")
        };
    }
}
