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
// Modified to verify supplier-scoped model codes (2026-12-22).
// Modified to verify multi-currency costing migration columns and backfills (2026-12-25).
// Modified to verify usage reservation schema and budget concurrency migrations (2026-12-25).
// Modified to verify fractional monetary quota persistence and migrations (2026-12-29).
// Modified to verify call reservation links in both database providers (2026-12-29).
// Modified to verify legacy call cost currency repairs (2026-12-29).
// Modified to verify durable pending settlement columns (2026-12-29).
// Modified to verify throttled session activity persistence (2026-12-29).
// Modified to verify auxiliary file keyset pagination translation (2026-12-30).
// Modified to verify nullable session evidence and stable ordering in both providers (2026-12-31).
// Modified to cover very small model costs in SQLite usage summaries (2026-12-31).

using Anex.Application.Common;
using Anex.Application.Cost;
using Anex.Application.Iam;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Configuration;
using Anex.Domain.Cost;
using Anex.Domain.Gateway;
using Anex.Domain.Iam;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using Anex.Infrastructure.Persistence;
using Anex.Infrastructure.Secrets;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.PostgreSql;
using Xunit;

namespace Anex.Infrastructure.Tests;

public sealed class PersistenceTests
{
    [Fact]
    public async Task SqliteCreatesSchemaEnforcesForeignKeysAndUsesWal()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.EnsureCreatedAsync();
            await new SqliteDatabaseProvider().ApplyOperationalSetupAsync(context);
            await context.Database.OpenConnectionAsync();
            using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = "PRAGMA foreign_keys;";
            Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
            command.CommandText = "PRAGMA journal_mode;";
            Assert.Equal("wal", (await command.ExecuteScalarAsync())?.ToString());

            var organization = new Organization(Guid.NewGuid(), "Org", "ORG", null, 0);
            var user = new User(Guid.NewGuid(), "subject", "User", "user@example.invalid", organization.Id);
            context.Organizations.Add(organization);
            context.Users.Add(user);
            await context.SaveChangesAsync();
            Assert.Single(await context.Users.ToArrayAsync());

            var now = DateTimeOffset.UtcNow;
            var call = new CallRecord(Guid.NewGuid(), "small-cost", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
            call.SetIdentity(user.Id, null, null, organization.Id);
            call.RecordUsage(1, 1, 0, 0, 0.00002m, "CNY");
            context.CallRecords.Add(call);
            await context.SaveChangesAsync();
            Assert.Equal(0.00002m, await context.CallRecords.SumAsync(item => (decimal?)item.NormalizedCost));

            var invalid = new User(Guid.NewGuid(), "invalid", "Invalid", "invalid@example.invalid", Guid.NewGuid());
            context.Users.Add(invalid);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task SqliteFileCursorQueryUsesKeysetPredicateAndLimit()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.EnsureCreatedAsync();
            var owner = Guid.NewGuid();
            var organization = Guid.NewGuid();
            var supplier = Guid.NewGuid();
            var createdAt = new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);
            var ids = Enumerable.Range(1, 5).Select(value => new Guid(value, 0, 0, new byte[8])).ToArray();
            var files = ids.Select(id => FileRecord.ReferenceSupplierFile(id, owner, owner, null, organization, supplier,
                id.ToString(), "batch", createdAt)).ToArray();
            context.Files.AddRange(files);
            await context.SaveChangesAsync();
            var cursor = files.OrderBy(file => file.Id.ToString()).ElementAt(1);
            var query = context.Files
                .Where(file => file.CreatedAt < cursor.CreatedAt ||
                    file.CreatedAt == cursor.CreatedAt && file.Id.ToString().CompareTo(cursor.Id.ToString()) > 0)
                .OrderByDescending(file => file.CreatedAt).ThenBy(file => file.Id.ToString()).Take(2);

            Assert.Contains("LIMIT", query.ToQueryString(), StringComparison.OrdinalIgnoreCase);
            var page = await query.ToArrayAsync();
            var expected = files.Where(file => file.Id.ToString().CompareTo(cursor.Id.ToString()) > 0)
                .OrderBy(file => file.Id.ToString()).Take(2).Select(file => file.Id).ToArray();
            Assert.Equal(expected, page.Select(file => file.Id).ToArray());
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [PostgresFact]
    public async Task PostgresFileCursorQueryUsesKeysetPredicateAndLimit()
    {
        await using var container = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("anex_test")
            .WithUsername("anex")
            .WithPassword("test-only")
            .Build();
        await container.StartAsync();
        var options = new DbContextOptionsBuilder<PostgresAnexDbContext>().UseNpgsql(container.GetConnectionString()).Options;
        await using var context = new PostgresAnexDbContext(options);
        await context.Database.MigrateAsync();
        var owner = Guid.NewGuid();
        var organization = Guid.NewGuid();
        var supplier = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero);
        var ids = Enumerable.Range(1, 5).Select(value => new Guid(value, 0, 0, new byte[8])).ToArray();
        var files = ids.Select(id => FileRecord.ReferenceSupplierFile(id, owner, owner, null, organization, supplier,
            id.ToString(), "batch", createdAt)).ToArray();
        context.Files.AddRange(files);
        await context.SaveChangesAsync();
        var cursor = files.OrderBy(file => file.Id.ToString()).ElementAt(1);
        var query = context.Files
            .Where(file => file.CreatedAt < cursor.CreatedAt ||
                file.CreatedAt == cursor.CreatedAt && file.Id.ToString().CompareTo(cursor.Id.ToString()) > 0)
            .OrderByDescending(file => file.CreatedAt).ThenBy(file => file.Id.ToString()).Take(2);

        Assert.Contains("LIMIT", query.ToQueryString(), StringComparison.OrdinalIgnoreCase);
        var page = await query.ToArrayAsync();
        var expected = files.Where(file => file.Id.ToString().CompareTo(cursor.Id.ToString()) > 0)
            .OrderBy(file => file.Id.ToString()).Take(2).Select(file => file.Id).ToArray();
        Assert.Equal(expected, page.Select(file => file.Id).ToArray());
    }

    [Fact]
    public async Task SqliteMigrationBaselineIncludesAllModules()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.MigrateAsync();
            Assert.Contains(context.Database.GetMigrations(), migration => migration.EndsWith("InitialSqlite", StringComparison.Ordinal));
            Assert.Empty(await context.Database.GetPendingMigrationsAsync());
            Assert.True(await context.Organizations.AnyAsync() == false);
            await context.Database.OpenConnectionAsync();
            using var command = context.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('Files','Batches','AuthorizationRequests');";
            Assert.Equal(3L, Convert.ToInt64(await command.ExecuteScalarAsync()));
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='index' AND name='IX_Models_SupplierId_Code' AND sql LIKE '%UNIQUE%';";
            Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
            command.CommandText = "PRAGMA table_info('AuthorizationRequests');";
            using var reader = await command.ExecuteReaderAsync();
            var columns = new List<string>();
            while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
            Assert.Contains("RowVersion", columns);
            reader.Close();
            command.CommandText = "PRAGMA table_info('NetworkAccessPolicies');";
            using var networkReader = await command.ExecuteReaderAsync();
            var networkColumns = new List<string>();
            while (await networkReader.ReadAsync()) networkColumns.Add(networkReader.GetString(1));
            Assert.Contains("OrgNodeIdsJson", networkColumns);
            Assert.Contains("RoleIdsJson", networkColumns);
            await networkReader.DisposeAsync();
            command.CommandText = "PRAGMA table_info('CallDetails');";
            using var callReader = await command.ExecuteReaderAsync();
            var callColumns = new List<string>();
            while (await callReader.ReadAsync()) callColumns.Add(callReader.GetString(1));
            await callReader.DisposeAsync();
            Assert.Contains("BaseCurrency", callColumns);
            Assert.Contains("ExchangeRate", callColumns);
            Assert.Contains("NormalizedCost", callColumns);
            Assert.Contains("NormalizedCachedSavings", callColumns);
            Assert.Contains("ReservationId", callColumns);
            command.CommandText = "PRAGMA table_info('Quotas');";
            using var quotaReader = await command.ExecuteReaderAsync();
            var quotaColumns = new List<string>();
            while (await quotaReader.ReadAsync()) quotaColumns.Add(quotaReader.GetString(1));
            await quotaReader.DisposeAsync();
            Assert.Contains("Currency", quotaColumns);
            command.CommandText = "PRAGMA table_info('PersonalModelOffers');";
            using var offerReader = await command.ExecuteReaderAsync();
            var offerColumns = new List<string>();
            while (await offerReader.ReadAsync()) offerColumns.Add(offerReader.GetString(1));
            await offerReader.DisposeAsync();
            Assert.Contains("CachedInputPerMillion", offerColumns);
            command.CommandText = "PRAGMA table_info('Budgets');";
            using var budgetReader = await command.ExecuteReaderAsync();
            var budgetColumns = new List<string>();
            while (await budgetReader.ReadAsync()) budgetColumns.Add(budgetReader.GetString(1));
            await budgetReader.DisposeAsync();
            Assert.Contains("ReservedAmount", budgetColumns);
            Assert.Contains("RowVersion", budgetColumns);
            command.CommandText = "PRAGMA table_info('QuotaUsages');";
            using var quotaUsageReader = await command.ExecuteReaderAsync();
            var quotaUsageColumns = new List<string>();
            while (await quotaUsageReader.ReadAsync()) quotaUsageColumns.Add(quotaUsageReader.GetString(1));
            await quotaUsageReader.DisposeAsync();
            Assert.Contains("Reserved", quotaUsageColumns);
            command.CommandText = "PRAGMA table_info('UsageReservations');";
            using var reservationReader = await command.ExecuteReaderAsync();
            var reservationColumns = new List<string>();
            while (await reservationReader.ReadAsync()) reservationColumns.Add(reservationReader.GetString(1));
            await reservationReader.DisposeAsync();
            Assert.Contains("PendingCallJson", reservationColumns);
            Assert.Contains("PendingSettlementJson", reservationColumns);
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='UsageReservations';";
            Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
            var sqliteScript = context.GetService<IMigrator>().GenerateScript(
                "20261224021403_AddMultiProviderAuthenticationSqlite", null, MigrationsSqlGenerationOptions.Default);
            Assert.Contains("UPDATE \"CallDetails\" SET \"NormalizedCost\" = COALESCE(\"SupplierReportedCost\", \"EstimatedCost\"), \"BaseCurrency\" = \"Currency\"", sqliteScript);
            Assert.Contains("UPDATE \"CallDetails\" SET \"BaseCurrency\" = \"Currency\" WHERE \"Currency\" <> 'CNY'", sqliteScript);
            Assert.Contains("UPDATE \"Quotas\" SET \"Currency\"", sqliteScript);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task SqlitePreservesNullableAuthenticationEvidenceAndOrdersTiedSessions()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.MigrateAsync();
            await AssertSessionAuthenticationRoundTripAsync(context);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    private static async Task AssertSessionAuthenticationRoundTripAsync(AnexDbContext context)
    {
        var now = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        var organization = new Organization(Guid.NewGuid(), "Session organization", Guid.NewGuid().ToString("N")[..12], null, 0);
        var user = new User(Guid.NewGuid(), Guid.NewGuid().ToString("N"), "Session owner", "session@example.invalid", organization.Id);
        var device = new Device(Guid.NewGuid(), "session-device", "anex-cli", "CLI", null);
        var legacy = new Session(Guid.NewGuid(), user.Id, device.Id, organization.Id, "anex-cli", "model:invoke",
            now.AddMinutes(15), now.AddHours(8));
        var verified = new Session(Guid.NewGuid(), user.Id, device.Id, organization.Id, "anex-cli", "model:invoke",
            now.AddMinutes(15), now.AddHours(8), now.AddMinutes(-5), ["pwd"]);
        legacy.Touch(now);
        verified.Touch(now);
        context.AddRange(organization, user, device, legacy, verified);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        AuthenticationService CreateService(Guid currentId) => new(new UnitOfWork(context),
            new FixedPermissionAccessor(new PermissionContext(user.Id, organization.Id, DataScopeKind.Self,
                [Anex.Domain.Permissions.SessionRead], [], null, currentId, device.Id.ToString())),
            new NoopAuditWriter(), new TestClock(now), new FixedTraceContext("session-test"), null!, null!, null!, null!, null!, null!, null!);
        var service = CreateService(verified.Id);
        var first = await service.GetMyDevicesAsync(1, 1);
        var second = await service.GetMyDevicesAsync(2, 1);
        Assert.True(first.IsSuccess, first.Error?.ToString());
        Assert.True(second.IsSuccess, second.Error?.ToString());
        Assert.NotEqual(Assert.Single(first.Value.Items).Session.Id, Assert.Single(second.Value.Items).Session.Id);
        var page = await service.GetMyDevicesAsync(1, 2);
        var restored = Assert.Single(page.Value.Items, row => row.Session.Id == verified.Id.ToString());
        Assert.Equal(now.AddMinutes(-5), (await context.Sessions.SingleAsync(item => item.Id == verified.Id)).AuthenticationTime);
        Assert.Equal(["pwd"], restored.Session.AuthenticationMethods);
        Assert.Empty(Assert.Single(page.Value.Items, row => row.Session.Id == legacy.Id.ToString()).Session.AuthenticationMethods);

        verified = await context.Sessions.SingleAsync(item => item.Id == verified.Id);
        verified.Revoke(now, "test");
        await context.SaveChangesAsync();
        var metrics = await CreateService(legacy.Id).GetDeviceSecurityMetricsAsync();
        Assert.True(metrics.IsSuccess, metrics.Error?.ToString());
        Assert.Null(metrics.Value.MfaCoverage);
    }

    [Fact]
    public async Task SqliteMigrationRoundTripsFractionalAmountQuotaLimits()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.GetService<IMigrator>().MigrateAsync("20261225072706_AddIdentityProviderManagementSqlite");
            var existing = new Quota(Guid.NewGuid(), "existing", QuotaDimension.Amount, QuotaPeriod.Day, 10m,
                null, null, null, null, "CNY");
            context.Quotas.Add(existing);
            await context.SaveChangesAsync();

            await context.Database.MigrateAsync();
            var fractional = new Quota(Guid.NewGuid(), "fractional", QuotaDimension.Amount, QuotaPeriod.Day, 0.75m,
                null, null, null, null, "CNY");
            context.Quotas.Add(fractional);
            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();
            Assert.Equal(10m, (await context.Quotas.SingleAsync(item => item.Id == existing.Id)).Limit);
            Assert.Equal(0.75m, (await context.Quotas.SingleAsync(item => item.Id == fractional.Id)).Limit);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task SqliteRepairMigrationRestoresOnlyLegacyCallCostCurrencies()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.GetService<IMigrator>().MigrateAsync("20261229073026_LinkCallDetailsToUsageReservationsSqlite");
            var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var organizationId = Guid.NewGuid();
            var employeeId = Guid.NewGuid();
            var legacy = new CallRecord(Guid.NewGuid(), "legacy-usd", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
            legacy.SetIdentity(employeeId, null, null, organizationId);
            legacy.SetRoute(Guid.NewGuid(), "Supplier", "upstream", "{}");
            legacy.RecordUsage(1, 1, 0, 0, 10m, "USD", null, 1m, "CNY");
            var converted = new CallRecord(Guid.NewGuid(), "converted-usd", ModelProtocol.OpenAiCompletions, "model", 200, now, now);
            converted.SetIdentity(employeeId, null, null, organizationId);
            converted.SetRoute(Guid.NewGuid(), "Supplier", "upstream", "{}");
            converted.RecordUsage(1, 1, 0, 0, 10m, "USD", null, 7m, "CNY");
            context.CallRecords.AddRange(legacy, converted);
            await context.SaveChangesAsync();

            await context.Database.MigrateAsync();
            context.ChangeTracker.Clear();

            Assert.Equal("USD", (await context.CallRecords.SingleAsync(item => item.Id == legacy.Id)).BaseCurrency);
            var storedConverted = await context.CallRecords.SingleAsync(item => item.Id == converted.Id);
            Assert.Equal("CNY", storedConverted.BaseCurrency);
            Assert.Equal(70m, storedConverted.NormalizedCost);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task TimestampsDecimalsAndDomainOutboxRoundTrip()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.EnsureCreatedAsync();
            var now = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
            var organization = new Organization(Guid.NewGuid(), "Before", "ORG", null, 0);
            context.Organizations.Add(organization);
            await context.SaveChangesAsync();
            organization.Move(null, 2);
            await context.SaveChangesAsync();
            Assert.Single(await context.OutboxEvents.ToArrayAsync());

            var supplier = new Supplier(Guid.NewGuid(), "Supplier", ModelProtocol.OpenAiCompletions,
                new Uri("https://supplier.invalid/v1"), "BearerToken");
            context.Suppliers.Add(supplier);
            await context.SaveChangesAsync();
            var model = new ModelDefinition(Guid.NewGuid(), "model", "Model", supplier.Id, ModelProtocol.OpenAiCompletions,
                "upstream", ModelCapabilities.Text, 8192, 1024);
            model.AddPrice(1.234567890123456789m, 2m, "CNY", now);
            context.Models.Add(model);
            await context.SaveChangesAsync();
            var price = await context.ModelPrices.SingleAsync();
            Assert.Equal(1.234567890123456789m, price.InputPerMillion);
            Assert.Equal(now, price.EffectiveFrom);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task SecurityEventsReceiveEffectivePolicyRetention()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.EnsureCreatedAsync();
            var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
            var organization = new Organization(Guid.NewGuid(), "Org", "ORG", null, 0);
            context.Organizations.Add(organization);
            var policy = new SecurityPolicy(Guid.NewGuid(), "Policy", organization.Id, 7, 30, now);
            context.SecurityPolicies.Add(policy);
            await context.SaveChangesAsync();
            var unitOfWork = new UnitOfWork(context);
            var writer = new SecurityEventWriter(unitOfWork, new TestClock(now));
            var id = await writer.RecordAsync("test", SecurityRisk.Low, null, null, organization.Id, "trace");
            var securityEvent = await context.SecurityEvents.SingleAsync(item => item.Id == id);
            Assert.Equal(now.AddDays(7), securityEvent.RetainUntil);
            Assert.False(securityEvent.CanDelete(now));
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    [Fact]
    public async Task DataProtectionEncryptsCredentialsWithoutPlaintextPersistence()
    {
        var directory = Path.Combine(Directory.GetCurrentDirectory(), ".artifacts", "keys-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var provider = DataProtectionProvider.Create(directory);
            var protector = new DataProtectionSecretProtector(provider);
            var encrypted = await protector.ProtectAsync("supplier-secret");
            Assert.DoesNotContain("supplier-secret", encrypted);
            Assert.Equal("supplier-secret", await protector.UnprotectAsync(encrypted));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void PostgresMigrationScriptEnablesMonthlyPartitionsAndAuxiliaryTables()
    {
        var options = new DbContextOptionsBuilder<PostgresAnexDbContext>()
            .UseNpgsql("Host=localhost;Database=anex;Username=anex;Password=test-only").Options;
        using var context = new PostgresAnexDbContext(options);
        var migrator = context.GetService<IMigrator>();
        var script = migrator.GenerateScript(null, null, MigrationsSqlGenerationOptions.Default);
        Assert.Contains("PARTITION BY RANGE (\"OccurredAt\")", script);
        Assert.Contains("UsageEvents_", script);
        Assert.Contains("AuditLogs_", script);
        Assert.Contains("CREATE TABLE \"Files\"", script);
        Assert.Contains("CREATE TABLE \"Batches\"", script);
        Assert.Contains("StateValue", script);
        Assert.Contains("NormalizedCost", script);
        Assert.Contains("CachedInputPerMillion", script);
        Assert.Contains("UPDATE \"CallDetails\" SET \"NormalizedCost\" = COALESCE(\"SupplierReportedCost\", \"EstimatedCost\"), \"BaseCurrency\" = \"Currency\"", script);
        Assert.Contains("UPDATE \"CallDetails\" SET \"BaseCurrency\" = \"Currency\" WHERE \"Currency\" <> 'CNY'", script);
        Assert.Contains("UPDATE \"Quotas\" SET \"Currency\"", script);
        Assert.Contains("CREATE TABLE \"UsageReservations\"", script);
        Assert.Contains("ReservedAmount", script);
        Assert.Contains("ALTER TABLE \"Quotas\" ALTER COLUMN \"Limit\" TYPE numeric", script);
        Assert.Contains("IX_CallDetails_ReservationId", script);
        Assert.Contains("PendingCallJson", script);
        Assert.Contains("PendingSettlementJson", script);
        Assert.Contains("TR_Budgets_RowVersion", script);
    }

    [PostgresFact]
    public async Task PostgresMigrationSupportsJsonbAndConcurrentUpdates()
    {
        await using var container = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("anex_test")
            .WithUsername("anex")
            .WithPassword("test-only")
            .Build();
        await container.StartAsync();
        var options = new DbContextOptionsBuilder<PostgresAnexDbContext>().UseNpgsql(container.GetConnectionString()).Options;
        await using var context = new PostgresAnexDbContext(options);
        await context.Database.MigrateAsync();
        await new PostgresDatabaseProvider().ApplyOperationalSetupAsync(context);
        Assert.Contains(context.Database.GetMigrations(), migration => migration.EndsWith("InitialPostgres", StringComparison.Ordinal));

        await context.Database.OpenConnectionAsync();
        using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT to_regclass('\"AuditArchivePartitions\"')";
        Assert.NotNull(await command.ExecuteScalarAsync());
        command.CommandText = "SELECT COUNT(*) FROM pg_class WHERE relkind='p' AND relname IN ('UsageEvents','AuditLogs');";
        Assert.Equal(2L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        command.CommandText = "SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE contype='p' AND conrelid IN ('\"UsageEvents\"'::regclass,'\"AuditLogs\"'::regclass);";
        var primaryKeys = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            primaryKeys.Add(reader.GetString(0));
        }

        await reader.DisposeAsync();
        Assert.Equal(2, primaryKeys.Count);
        Assert.All(primaryKeys, definition => Assert.Contains("PRIMARY KEY (\"Id\", \"OccurredAt\")", definition, StringComparison.OrdinalIgnoreCase));
        command.CommandText = "SELECT COUNT(*) FROM pg_indexes WHERE indexname IN ('ix_usageevents_payload_fulltext','ix_auditlogs_metadata_fulltext');";
        Assert.Equal(2L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        command.CommandText = "SELECT COUNT(*) FROM pg_indexes WHERE lower(indexname)='ix_models_supplierid_code' AND indexdef LIKE '%UNIQUE%';";
        Assert.Equal(1L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        command.CommandText = "SELECT COUNT(*) FROM pg_trigger WHERE tgname IN ('TR_RefreshTokens_RowVersion','TR_AuthorizationRequests_RowVersion','TR_QuotaUsages_RowVersion','TR_Budgets_RowVersion');";
        Assert.Equal(4L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        command.CommandText = "SELECT COUNT(*) FROM pg_inherits WHERE inhparent IN ('\"UsageEvents\"'::regclass,'\"AuditLogs\"'::regclass);";
        Assert.True(Convert.ToInt64(await command.ExecuteScalarAsync()) >= 48);
        var organization = new Organization(Guid.NewGuid(), "Postgres Org", "PG", null, 0);
        context.Organizations.Add(organization);
        await context.SaveChangesAsync();
        Assert.Single(await context.Organizations.ToArrayAsync());
        await AssertSessionAuthenticationRoundTripAsync(context);

        await using var second = new PostgresAnexDbContext(options);
        var quota = new Anex.Domain.Cost.Quota(Guid.NewGuid(), "quota", Anex.Domain.QuotaDimension.Requests,
            Anex.Domain.QuotaPeriod.Day, 100, null, null, null, null);
        context.Quotas.Add(quota);
        await context.SaveChangesAsync();
        var firstUsage = new QuotaUsage { QuotaId = quota.Id, PeriodStart = DateTimeOffset.UtcNow, PeriodEnd = DateTimeOffset.UtcNow.AddDays(1) };
        context.QuotaUsages.Add(firstUsage);
        await context.SaveChangesAsync();
        var concurrent = await second.QuotaUsages.SingleAsync();
        firstUsage.Used = 1;
        concurrent.Used = 2;
        await context.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
    }

    [PostgresFact]
    public async Task PostgresReservationsPreventConcurrentBudgetOverrunAndSettleAtomically()
    {
        await using var container = new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("anex_test")
            .WithUsername("anex")
            .WithPassword("test-only")
            .Build();
        await container.StartAsync();
        var options = new DbContextOptionsBuilder<PostgresAnexDbContext>().UseNpgsql(container.GetConnectionString()).Options;
        var now = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        Guid organizationId;
        Guid budgetId;
        await using (var setup = new PostgresAnexDbContext(options))
        {
            await setup.Database.MigrateAsync();
            var organization = new Organization(Guid.NewGuid(), "Reservation Org", "RES", null, 0);
            organizationId = organization.Id;
            var supplier = new Supplier(Guid.NewGuid(), "Reservation Supplier", Anex.Domain.ModelProtocol.OpenAiCompletions,
                new Uri("https://reservation.invalid/v1"), "BearerToken");
            var model = new ModelDefinition(Guid.NewGuid(), "reservation-model", "Reservation Model", supplier.Id,
                Anex.Domain.ModelProtocol.OpenAiCompletions, "upstream", ModelCapabilities.Text, 8192, 1024);
            var budget = new Budget(Guid.NewGuid(), organization.Id, null, "Reservation budget", 15m, "CNY",
                now.AddDays(-1), now.AddDays(1));
            budgetId = budget.Id;
            await setup.Organizations.AddAsync(organization);
            await setup.Suppliers.AddAsync(supplier);
            await setup.Models.AddAsync(model);
            await setup.Budgets.AddAsync(budget);
            await setup.SaveChangesAsync();
        }

        CostService Service(PostgresAnexDbContext context, string traceId)
        {
            var unitOfWork = new UnitOfWork(context);
            var permissions = new FixedPermissionAccessor(new PermissionContext(Guid.NewGuid(), organizationId,
                DataScopeKind.Organization,
                [Anex.Domain.Permissions.PlatformAdmin, Anex.Domain.Permissions.CostRead, Anex.Domain.Permissions.CostManage],
                []));
            var converter = new CurrencyConverter(unitOfWork, new FixedCostPolicy());
            return new CostService(unitOfWork, permissions, new NoopAuditWriter(), new FixedCostClock(now),
                new FixedTraceContext(traceId), converter);
        }

        await using var firstContext = new PostgresAnexDbContext(options);
        await using var secondContext = new PostgresAnexDbContext(options);
        var firstService = Service(firstContext, "reservation-first");
        var secondService = Service(secondContext, "reservation-second");
        var reservations = await Task.WhenAll(
            firstService.ReserveUsageAsync("reservation-model", 1, 1, 10m, "CNY", now.AddMinutes(5)),
            secondService.ReserveUsageAsync("reservation-model", 1, 1, 10m, "CNY", now.AddMinutes(5)));
        Assert.Single(reservations, result => result.IsSuccess);
        var rejected = Assert.Single(reservations, result => !result.IsSuccess);
        Assert.Equal("budget-exceeded", rejected.Error!.Code);

        await using (var verify = new PostgresAnexDbContext(options))
        {
            var budget = await verify.Budgets.SingleAsync(item => item.Id == budgetId);
            Assert.Equal(10m, budget.ReservedAmount);
            Assert.Equal(1, await verify.UsageReservations.CountAsync(item => item.Status == UsageReservation.ReservedStatus));
        }

        Guid concurrencyReservationId;
        await using (var seed = new PostgresAnexDbContext(options))
        {
            var reservation = new UsageReservation(Guid.NewGuid(), organizationId, "concurrency-trace",
                now, now.AddMinutes(5), now, "[]");
            concurrencyReservationId = reservation.Id;
            seed.UsageReservations.Add(reservation);
            await seed.SaveChangesAsync();
        }

        await using (var first = new PostgresAnexDbContext(options))
        await using (var second = new PostgresAnexDbContext(options))
        {
            var firstReservation = await first.UsageReservations.SingleAsync(item => item.Id == concurrencyReservationId);
            var secondReservation = await second.UsageReservations.SingleAsync(item => item.Id == concurrencyReservationId);
            firstReservation.Settle(now);
            await new UnitOfWork(first).SaveChangesAsync();
            secondReservation.Release(now);
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => new UnitOfWork(second).SaveChangesAsync());
        }

        var winner = reservations[0].IsSuccess ? firstService : secondService;
        var lease = reservations.Single(result => result.IsSuccess).Value;
        var settled = await winner.SettleUsageAsync(lease.Id, new UsageSettlement(1, 1, 1, 7m, "CNY"));
        Assert.True(settled.IsSuccess, settled.Error?.ToString());
        await using (var verify = new PostgresAnexDbContext(options))
        {
            var budget = await verify.Budgets.SingleAsync(item => item.Id == budgetId);
            Assert.Equal(0m, budget.ReservedAmount);
            Assert.Equal(7m, budget.UsedAmount);
            Assert.Equal(1, await verify.UsageReservations.CountAsync(item =>
                item.Status == UsageReservation.SettledStatus && item.TraceId != "concurrency-trace"));
        }
    }

    [Fact]
    public async Task SessionValidationThrottlesLastActivityWrites()
    {
        var path = NewDatabasePath();
        try
        {
            var options = new DbContextOptionsBuilder<SqliteAnexDbContext>().UseSqlite("Data Source=" + path).Options;
            await using var context = new SqliteAnexDbContext(options);
            await context.Database.EnsureCreatedAsync();
            var now = DateTimeOffset.UtcNow;
            var organization = new Organization(Guid.NewGuid(), "Org", "ORG", null, 0);
            var user = new User(Guid.NewGuid(), "session-user", "Session User", "session@example.invalid", organization.Id);
            var device = new Device(Guid.NewGuid(), "session-device", "Cli", null, null);
            var session = new Session(Guid.NewGuid(), user.Id, device.Id, organization.Id, "anex-cli", "model:invoke",
                now.AddMinutes(15), now.AddDays(1));
            session.Touch(now.AddMinutes(-6));
            context.AddRange(organization, user, device, session);
            await context.SaveChangesAsync();
            var unitOfWork = new UnitOfWork(context);
            var permissions = new FixedPermissionAccessor(new PermissionContext(user.Id, organization.Id, DataScopeKind.Self,
                [Anex.Domain.Permissions.SessionRead], [], null, session.Id, device.Id.ToString()));
            AuthenticationService CreateService(DateTimeOffset at) => new(unitOfWork, permissions, new NoopAuditWriter(),
                new TestClock(at), new FixedTraceContext("session-test"), null!, null!, null!, null!, null!, null!, null!);

            var first = await CreateService(now).ValidateCurrentSessionAsync();
            Assert.True(first.IsSuccess, first.Error?.ToString());
            var lastActivity = session.LastActivityAt;
            var second = await CreateService(now.AddMinutes(1)).ValidateCurrentSessionAsync();
            Assert.True(second.IsSuccess, second.Error?.ToString());
            Assert.Equal(lastActivity, session.LastActivityAt);
        }
        finally
        {
            DeleteDatabase(path);
        }
    }

    private static string NewDatabasePath()
    {
        var directory = Path.Combine(Directory.GetCurrentDirectory(), ".artifacts", "sqlite-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "anex.db");
    }

    private static void DeleteDatabase(string path)
    {
        SqliteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var file = path + suffix;
            if (File.Exists(file)) File.Delete(file);
        }

        var directory = Path.GetDirectoryName(path);
        if (directory is not null && Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}

public sealed class TestClock(DateTimeOffset now) : IApplicationClock
{
    public DateTimeOffset UtcNow => now;
}

public sealed class FixedCostClock(DateTimeOffset now) : IApplicationClock
{
    public DateTimeOffset UtcNow => now;
}

public sealed class FixedCostPolicy : ICostPolicy
{
    public string DefaultCurrency => "CNY";
}

public sealed class FixedPermissionAccessor(PermissionContext context) : IPermissionContextAccessor
{
    public PermissionContext Current { get; } = context;
}

public sealed class FixedTraceContext(string traceId) : ITraceContextAccessor
{
    public string TraceId { get; } = traceId;
}

public sealed class NoopAuditWriter : IAuditWriter
{
    public Task WriteAsync(string action, string resourceType, string resourceId, string result,
        string traceId, string metadataJson = "{}", string category = "Management",
        Guid? organizationId = null, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class PostgresFactAttribute : FactAttribute
{
    private static readonly Lazy<bool> DockerAvailable = new(() =>
        OperatingSystem.IsWindows()
            ? File.Exists(@"\\.\pipe\docker_engine")
            : File.Exists("/var/run/docker.sock"));

    public PostgresFactAttribute()
    {
        if (!DockerAvailable.Value)
        {
            Skip = "Docker is unavailable; PostgreSQL integration test is skipped.";
        }
    }
}
