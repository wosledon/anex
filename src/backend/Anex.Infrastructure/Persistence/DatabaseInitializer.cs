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
// Modified to import configured identity providers into persistent storage (2026-12-25).

using Anex.Application.Common;
using Anex.Application.Iam;
using Anex.Domain.Iam;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Anex.Infrastructure.Persistence;

public sealed class DatabaseInitializer(AnexDbContext context, IDatabaseProvider provider,
    DevelopmentDataSeeder seeder, IConfiguration configuration, IHostEnvironment environment,
    IAuthConfiguration authConfiguration, ISecretProtector secrets)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var options = configuration.GetSection("Database").Get<DatabaseOptions>() ?? new DatabaseOptions();
        if (provider.IsSqlite)
        {
            var builder = new SqliteConnectionStringBuilder(options.ConnectionString);
            if (!string.IsNullOrWhiteSpace(builder.DataSource) && builder.DataSource != ":memory:" &&
                builder.Mode != SqliteOpenMode.Memory && !builder.DataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
            {
                var fullPath = Path.GetFullPath(builder.DataSource);
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
                builder.DataSource = fullPath;
                if (context.Database.GetConnectionString() != builder.ToString())
                {
                    await context.Database.CloseConnectionAsync();
                    context.Database.SetConnectionString(builder.ToString());
                }
            }
        }

        if (options.AutoMigrate)
        {
            var migrations = context.Database.GetMigrations().ToArray();
            if (migrations.Length > 0)
            {
                await context.Database.MigrateAsync(cancellationToken);
            }
            else
            {
                await context.Database.EnsureCreatedAsync(cancellationToken);
            }
        }
        else if (!await context.Database.CanConnectAsync(cancellationToken))
        {
            throw new InvalidOperationException("The configured database is unavailable and AutoMigrate is disabled.");
        }

        await provider.ApplyOperationalSetupAsync(context, cancellationToken);
        await ImportConfiguredIdentityProvidersAsync(cancellationToken);
        if (options.SeedDevelopmentData || environment.IsDevelopment())
        {
            await seeder.SeedAsync(cancellationToken);
        }
    }

    private async Task ImportConfiguredIdentityProvidersAsync(CancellationToken cancellationToken)
    {
        if (await context.IdentityProviders.AnyAsync(cancellationToken) ||
            authConfiguration.ExternalIdentityProviders.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var sortOrder = 0;
        foreach (var provider in authConfiguration.ExternalIdentityProviders)
        {
            if (provider.Kind.Equals("Development", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var protectedSecret = string.IsNullOrWhiteSpace(provider.ClientSecret)
                ? null
                : await secrets.ProtectAsync(provider.ClientSecret, cancellationToken);
            context.IdentityProviders.Add(new IdentityProvider(Guid.NewGuid(), provider.Id, provider.DisplayName,
                provider.Kind, provider.ClientId, protectedSecret, provider.Authority, provider.Scopes, true, sortOrder++,
                provider.TenantRestriction, provider.SubjectClaim, provider.EmailClaim, provider.DisplayNameClaim, now));
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
