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
// Modified for models.dev supplier and model selection (2026-12-22).
// Modified to stop automatic models.dev catalog sync (2026-12-23).
// Modified to keep personal routes enabled during transient supplier health failures (2026-12-25).
// Modified to preserve unresolved organization sync conflicts (2026-12-25).
// Modified to release expired usage reservations before quota cleanup (2026-12-25).
// Modified to complete organization sync runs after timeouts and cancellation (2026-12-29).

using System.Net.Http.Json;
using System.Text.Json;
using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Application.Cost;
using Anex.Application.Security;
using Anex.Contracts.Realtime;
using Anex.Domain;
using Anex.Domain.Catalog;
using Anex.Domain.Configuration;
using Anex.Domain.Cost;
using Anex.Domain.Iam;
using Anex.Domain.Routing;
using Anex.Domain.Security;
using Anex.Domain.Telemetry;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Anex.Infrastructure.Jobs;

public sealed class OrganizationSyncJob(IUnitOfWork unitOfWork, IHttpClientFactory clients,
    IConfiguration configuration, IApplicationClock clock, IAuditWriter auditWriter) : IOrganizationSyncJob
{
    public async Task ExecuteAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var run = await unitOfWork.Repository<OrganizationSyncRun>().FindAsync(runId, cancellationToken)
                 ?? throw new InvalidOperationException("The organization sync run does not exist.");
        try
        {
            var endpoint = configuration["OrganizationSync:Endpoint"];
            if (string.IsNullOrWhiteSpace(endpoint))
            {
                run.Fail(clock.UtcNow, "not-configured", "OrganizationSync:Endpoint is not configured.");
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return;
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            var token = configuration["OrganizationSync:Token"];
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Add("Authorization", "Bearer " + token);
            }

            using var response = await clients.CreateClient("organization-sync").SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                run.Fail(clock.UtcNow, "upstream-error", "The organization source returned an error.");
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return;
            }

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken),
                cancellationToken: cancellationToken);
            var organizations = document.RootElement.TryGetProperty("organizations", out var orgs) ? orgs : default;
            var users = document.RootElement.TryGetProperty("users", out var userElement) ? userElement : default;
            var mapping = new Dictionary<string, Guid>();
            var created = 0;
            var updated = 0;
            var conflicts = new List<object>();
            if (organizations.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in organizations.EnumerateArray())
                {
                    var externalId = Read(item, "externalId", "id");
                    var existing = unitOfWork.Repository<Organization>().Query().FirstOrDefault(o => o.ExternalId == externalId);
                    if (existing is null)
                    {
                        var name = Read(item, "name");
                        existing = new Organization(Guid.NewGuid(), name, Read(item, "code", externalId), null,
                            ReadInt(item, "sortOrder"), externalId);
                        await unitOfWork.Repository<Organization>().AddAsync(existing);
                        created++;
                    }
                    else
                    {
                        var sourceName = Read(item, "name");
                        var pending = unitOfWork.Repository<OrganizationSyncConflict>().Query()
                            .Where(conflict => conflict.EntityType == "Organization" &&
                                conflict.EntityId == existing.Id.ToString() && conflict.ResolvedAt == null)
                            .ToArray();
                        if (existing.Name == sourceName)
                        {
                            foreach (var conflict in pending)
                            {
                                conflict.Resolve("AuthoritativeSourceWins", clock.UtcNow);
                            }
                            existing.MarkSyncConflict(false);
                        }
                        else
                        {
                            var manualDecision = unitOfWork.Repository<OrganizationSyncConflict>().Query()
                                .Any(conflict => conflict.EntityType == "Organization" &&
                                    conflict.EntityId == existing.Id.ToString() &&
                                    conflict.SourceValue == sourceName && conflict.LocalValue == existing.Name &&
                                    conflict.ResolvedAt != null && conflict.Resolution == "ManualOverride");
                            if (manualDecision)
                            {
                                foreach (var conflict in pending)
                                {
                                    conflict.Resolve("ManualOverride", clock.UtcNow);
                                }
                                existing.MarkSyncConflict(false);
                            }
                            else
                            {
                                existing.MarkSyncConflict();
                                if (pending.Length == 0)
                                {
                                    conflicts.Add(new { entityType = "Organization", entityId = existing.Id, sourceValue = sourceName, localValue = existing.Name });
                                }
                                else
                                {
                                    foreach (var conflict in pending)
                                    {
                                        conflict.Refresh(sourceName, existing.Name);
                                    }
                                }
                            }
                        }
                        updated++;
                    }

                    mapping[externalId] = existing.Id;
                }

                foreach (var item in organizations.EnumerateArray())
                {
                    var externalId = Read(item, "externalId", "id");
                    var parentExternalId = Read(item, "parentExternalId", "parentId");
                    var organization = await unitOfWork.Repository<Organization>().FindAsync(mapping[externalId]);
                    organization!.Move(parentExternalId.Length > 0 && mapping.TryGetValue(parentExternalId, out var parent) ? parent : null,
                        ReadInt(item, "sortOrder"));
                }
            }

            var disabled = 0;
            if (users.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in users.EnumerateArray())
                {
                    var subject = Read(item, "subject", "employeeNumber", "email");
                    var externalOrg = Read(item, "orgExternalId", "orgNodeId");
                    var user = unitOfWork.Repository<User>().Query(u => u.Sessions, u => u.PersonalRoutes, u => u.PersonalSuppliers)
                        .FirstOrDefault(u => u.Subject == subject);
                    var disabledBySource = Read(item, "status").Equals("departed", StringComparison.OrdinalIgnoreCase) ||
                                           Read(item, "status").Equals("disabled", StringComparison.OrdinalIgnoreCase);
                    if (!mapping.TryGetValue(externalOrg, out var organizationId))
                    {
                        if (disabledBySource && user is not null)
                        {
                            DisableUser(user);
                            disabled++;
                        }
                        continue;
                    }

                    if (user is null)
                    {
                        user = new User(Guid.NewGuid(), subject, Read(item, "displayName", "name"), Read(item, "email"), organizationId);
                        await unitOfWork.Repository<User>().AddAsync(user);
                        created++;
                    }
                    else
                    {
                        user.ChangeOrganization(organizationId);
                        updated++;
                    }

                    if (disabledBySource)
                    {
                        DisableUser(user);
                        disabled++;
                    }
                }
            }

            foreach (var conflict in conflicts)
            {
                using var json = JsonDocument.Parse(JsonSerializer.Serialize(conflict));
                await unitOfWork.Repository<OrganizationSyncConflict>().AddAsync(new OrganizationSyncConflict(Guid.NewGuid(),
                    "Organization", json.RootElement.GetProperty("entityId").GetString()!,
                    json.RootElement.GetProperty("sourceValue").GetString(), json.RootElement.GetProperty("localValue").GetString()));
            }

            run.Complete(clock.UtcNow, created, updated, disabled, conflicts.Count, 0,
                JsonSerializer.Serialize(new { created, updated, disabled, conflicts = conflicts.Count }));
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await auditWriter.WriteAsync("organization.sync.complete", "OrganizationSyncRun", run.Id.ToString(), "Success",
                Guid.NewGuid().ToString(), category: "Management");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or TimeoutException ||
            (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            run.Fail(clock.UtcNow, "sync-failed", "The organization synchronization failed.");
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            run.Fail(clock.UtcNow, "sync-cancelled", "The organization synchronization was cancelled.");
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    private void DisableUser(User user)
    {
        user.Disable(clock.UtcNow);
        foreach (var apiKey in unitOfWork.Repository<ApiKey>().Query()
                     .Where(key => key.OwnerUserId == user.Id && key.Status == EntityStatus.Enabled).ToArray())
        {
            apiKey.Revoke(clock.UtcNow, "owner-disabled");
        }
    }

    private static string Read(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }

    private static int ReadInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;
}

public interface IOrganizationSyncJob
{
    Task ExecuteAsync(Guid runId, CancellationToken cancellationToken = default);
}

public sealed class OrganizationSyncSchedulerJob(IUnitOfWork unitOfWork, IApplicationClock clock,
    IJobEnqueuer jobs, IAuditWriter auditWriter) : IOrganizationSyncSchedulerJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var run = new OrganizationSyncRun(Guid.NewGuid(), "HrApi", "Scheduled", clock.UtcNow);
        await unitOfWork.Repository<OrganizationSyncRun>().AddAsync(run, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await jobs.EnqueueOrganizationSyncAsync(run.Id);
        await auditWriter.WriteAsync("organization.sync.schedule", "OrganizationSyncRun", run.Id.ToString(), "Success",
            Guid.NewGuid().ToString(), category: "Management");
    }
}

public interface IOrganizationSyncSchedulerJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class HealthCheckJob(IServiceScopeFactory scopes, ILogger logger) : IHealthCheckJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var probe = scope.ServiceProvider.GetRequiredService<ISupplierProbe>();
        foreach (var supplier in await unitOfWork.Repository<Supplier>().Query(s => s.Credentials).ToListAsync(cancellationToken))
        {
            var credential = supplier.Credentials.FirstOrDefault(c => c.Status == EntityStatus.Enabled);
            if (credential is null)
            {
                continue;
            }

            var result = await probe.ProbeAsync(supplier, credential, cancellationToken);
            logger.LogInformation("Supplier {SupplierId} health {Healthy}", supplier.Id, result.Healthy);
        }

        foreach (var supplier in await unitOfWork.Repository<PersonalSupplier>().Query().Where(s => !s.IsEnterpriseDefault).ToListAsync(cancellationToken))
        {
            var result = await probe.ProbeAsync(supplier, cancellationToken);
            supplier.SetHealth(result.Healthy, result.LatencyMilliseconds ?? 0, DateTimeOffset.UtcNow);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

public interface IHealthCheckJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class OutboxDispatcher(IUnitOfWork unitOfWork, IRealtimePublisher realtime,
    IApplicationClock clock, ILogger<OutboxDispatcher> logger) : IOutboxDispatcher
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var events = await unitOfWork.Repository<OutboxEvent>().Query()
            .Where(e => e.Status == "Pending" && (e.NextAttemptAt == null || e.NextAttemptAt <= clock.UtcNow))
            .OrderBy(e => e.OccurredAt).Take(100).ToListAsync(cancellationToken);
        foreach (var outboxEvent in events)
        {
            try
            {
                using var payload = JsonDocument.Parse(outboxEvent.PayloadJson);
                var traceId = ReadString(payload.RootElement, "traceId", "TraceId") ?? outboxEvent.EventId;
                var data = payload.RootElement.TryGetProperty("data", out var eventData) ? eventData : payload.RootElement;
                var scope = new SignalRMessageScope(
                    ReadGuid(data, "orgNodeId", "OrgNodeId", "OrganizationId") is { } org ? [org.ToString()] : [],
                    ReadGuid(data, "employeeId", "EmployeeId", "UserId") is { } employee ? [employee.ToString()] : [],
                    ReadGuid(data, "workloadIdentityId", "WorkloadIdentityId") is { } workload ? [workload.ToString()] : []);
                var method = outboxEvent.EventType switch
                {
                    "tool.approval-recorded" => SignalRMethods.UsageEventReceived,
                    "config.release-completed" => SignalRMethods.ConfigReleaseCompleted,
                    "RoutePublishedEvent" => SignalRMethods.RouteUpdated,
                    "SessionRevokedEvent" => SignalRMethods.SessionRevoked,
                    "PersonalRouteStoppedEvent" => SignalRMethods.PersonalRouteStatusChanged,
                    "alert.triggered" => SignalRMethods.AlertTriggered,
                    "model.completed" => SignalRMethods.DashboardMetricsUpdated,
                    "telemetry.batch-accepted" => SignalRMethods.UsageEventReceived,
                    _ => SignalRMethods.Notification
                };
                await realtime.PublishAsync(method, scope, new { outboxEvent.EventType, outboxEvent.EventId, traceId }, cancellationToken);
                outboxEvent.MarkDelivered(clock.UtcNow);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Outbox event {EventId} delivery failed", outboxEvent.EventId);
                outboxEvent.MarkFailed(exception.GetType().Name, clock.UtcNow, TimeSpan.FromSeconds(Math.Min(300, 5 * Math.Pow(2, outboxEvent.AttemptCount))));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static string? ReadString(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }

        return null;
    }

    private static Guid? ReadGuid(JsonElement element, params string[] names) =>
        Guid.TryParse(ReadString(element, names), out var value) ? value : null;
}

public interface IOutboxDispatcher
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class RetentionCleanupJob(IUnitOfWork unitOfWork, IApplicationClock clock, IAuditWriter auditWriter) : IRetentionCleanupJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var logs = await unitOfWork.Repository<AuditLog>().Query().Where(a => !a.LegalHold && a.RetainUntil != null && a.RetainUntil <= clock.UtcNow).ToListAsync(cancellationToken);
        var securityEvents = (await unitOfWork.Repository<SecurityEvent>().Query().Where(e => !e.LegalHold).ToListAsync(cancellationToken))
            .Where(e => e.CanDelete(clock.UtcNow)).ToList();
        foreach (var log in logs)
        {
            unitOfWork.Repository<AuditLog>().Remove(log);
        }

        foreach (var securityEvent in securityEvents)
        {
            unitOfWork.Repository<SecurityEvent>().Remove(securityEvent);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await auditWriter.WriteAsync("retention.cleanup", "Security", "retention", "Success", Guid.NewGuid().ToString(),
            JsonSerializer.Serialize(new { auditDeleted = logs.Count, securityDeleted = securityEvents.Count }), "Security");
    }
}

public interface IRetentionCleanupJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class AlertEscalationJob(IServiceScopeFactory scopes) : IAlertEscalationJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAlertService>().EscalateDueAsync();
    }
}

public interface IAlertEscalationJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class AuditArchiveJob(IUnitOfWork unitOfWork, IAuditWriter auditWriter, ILogger logger) : IAuditArchiveJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var logs = await unitOfWork.Repository<AuditLog>().Query().Where(a => !a.LegalHold).OrderBy(a => a.OccurredAt).ToListAsync(cancellationToken);
        var invalid = logs.Count(log => !log.VerifyIntegrity());
        if (invalid > 0)
        {
            logger.LogWarning("Audit integrity verification found {Count} invalid records", invalid);
        }

        await auditWriter.WriteAsync("audit.archive.verify", "AuditLog", "archive", invalid == 0 ? "Success" : "Failure",
            Guid.NewGuid().ToString(), JsonSerializer.Serialize(new { verified = logs.Count, invalid }), "Security");
    }
}

public interface IAuditArchiveJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class QuotaRefreshJob(IUnitOfWork unitOfWork, IApplicationClock clock, IAuditWriter auditWriter,
    ICostService costs) : IQuotaRefreshJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var released = await costs.ReleaseExpiredReservationsAsync(cancellationToken);
        var usages = await unitOfWork.Repository<QuotaUsage>().Query().ToListAsync(cancellationToken);
        var expired = usages.Where(u => u.Reserved == 0 && u.PeriodEnd <= clock.UtcNow).ToList();
        foreach (var usage in expired)
        {
            unitOfWork.Repository<QuotaUsage>().Remove(usage);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await auditWriter.WriteAsync("quota.refresh", "QuotaUsage", "periodic", "Success", Guid.NewGuid().ToString(),
            JsonSerializer.Serialize(new { removed = expired.Count, releasedReservations = released.IsSuccess ? released.Value : 0 }), "Management");
    }
}

public interface IQuotaRefreshJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}

public sealed class CostCalibrationJob(IUnitOfWork unitOfWork, IApplicationClock clock, IAuditWriter auditWriter) : ICostCalibrationJob
{
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var start = clock.UtcNow.AddHours(-1);
        var calls = await unitOfWork.Repository<CallRecord>().Query().Where(c => c.StartedAt >= start && c.StartedAt <= clock.UtcNow).ToListAsync(cancellationToken);
        var calibrated = calls.Count(c => c.SupplierReportedCost is not null);
        await auditWriter.WriteAsync("cost.calibrate", "CallDetails", "hourly", "Success", Guid.NewGuid().ToString(),
            JsonSerializer.Serialize(new { calls = calls.Count, calibrated }), "Management");
    }
}

public interface ICostCalibrationJob
{
    Task ExecuteAsync(CancellationToken cancellationToken = default);
}
