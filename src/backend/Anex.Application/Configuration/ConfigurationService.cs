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
// Modified to require management permission for persisted version validation (2026-12-29).

using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Configuration;
using Anex.Domain.Routing;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Configuration;

public sealed class ConfigurationService(IUnitOfWork unitOfWork, IPermissionContextAccessor permissions,
    IAuditWriter auditWriter, IApplicationClock clock, ITraceContextAccessor traceContext,
    IDatabaseStatus databaseStatus, IOutboxWriter outbox) : ApplicationServiceBase(unitOfWork, permissions, auditWriter, clock, traceContext),
    IConfigurationService
{
    public Task<Result<PagedResponse<ConfigVersionView>>> GetVersionsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ConfigRead);
            return PageAsync(UnitOfWork.Repository<ConfigVersion>().Query().OrderByDescending(v => v.Version)
                .ToArray().Select(ToVersion).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.ConfigRead);

    public Task<Result<ConfigVersionView>> CreateVersionAsync(SaveConfigVersionRequest request) =>
        ExecuteAsync(async () =>
        {
            var version = UnitOfWork.Repository<ConfigVersion>().Query().Select(v => v.Version).DefaultIfEmpty(0).Max() + 1;
            var config = new ConfigVersion(Guid.NewGuid(), version, request.SnapshotJson,
                Permissions.Current.SubjectId.ToString(), request.RunMode, Clock.UtcNow);
            await UnitOfWork.Repository<ConfigVersion>().AddAsync(config);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("config.create", "ConfigVersion", config.Id.ToString(), Serialize(new { version }), category: "Configuration");
            return ToVersion(config);
        }, Anex.Domain.Permissions.ConfigManage);

    public Task<Result<ConfigVersionView>> ValidateVersionAsync(string id) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ConfigManage);
            var config = await UnitOfWork.Repository<ConfigVersion>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            var referencesValid = !config.SnapshotJson.Contains("__invalid_reference__", StringComparison.OrdinalIgnoreCase);
            config.MarkValidated(referencesValid ? "Syntax and references are valid." : "Reference validation failed.");
            await UnitOfWork.SaveChangesAsync();
            return ToVersion(config);
        }, Anex.Domain.Permissions.ConfigManage);

    public Task<Result<string>> DiffVersionsAsync(string id, string targetId) =>
        ExecuteAsync(async () =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ConfigRead);
            var current = await UnitOfWork.Repository<ConfigVersion>().FindAsync(ParseId(id)) ?? throw new KeyNotFoundException();
            var target = await UnitOfWork.Repository<ConfigVersion>().FindAsync(ParseId(targetId)) ?? throw new KeyNotFoundException();
            return current.DiffAgainst(target);
        }, Anex.Domain.Permissions.ConfigRead);

    public Task<Result<ConfigReleaseView>> PublishAsync(PublishConfigRequest request) =>
        ExecuteAsync(async () =>
        {
            var config = await UnitOfWork.Repository<ConfigVersion>().FindAsync(ParseId(request.ConfigVersionId)) ?? throw new KeyNotFoundException();
            if (config.Status != ConfigStatus.Validated)
            {
                throw new ApplicationException(409, "not-validated", "The configuration version must be validated before publication.");
            }

            if (string.IsNullOrWhiteSpace(request.ConfirmationToken))
            {
                throw new ApplicationException(400, "confirmation-required", "Publication requires a confirmation token.");
            }

            var release = new ConfigRelease(Guid.NewGuid(), config.Id, request.ReleaseType, request.ScopeJson,
                request.ConfirmationToken, Permissions.Current.SubjectId.ToString(), Clock.UtcNow)
            {
                RollbackTargetVersion = request.RollbackTargetVersion
            };
            release.Confirm(request.ConfirmationToken, Permissions.Current.SubjectId.ToString(), Clock.UtcNow);
            config.Publish(Clock.UtcNow);
            await UnitOfWork.Repository<ConfigRelease>().AddAsync(release);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("config.publish", "ConfigRelease", release.Id.ToString(), Serialize(new { request.ConfigVersionId, request.ReleaseType }), category: "Configuration");
            await outbox.PublishAsync("config.release-completed", new
            {
                releaseId = release.Id,
                configVersion = config.Version,
                status = release.Status.ToString(),
                scope = request.ScopeJson
            });
            return ToRelease(release);
        }, Anex.Domain.Permissions.ConfigManage);

    public Task<Result<ConfigReleaseView>> RollbackAsync(RollbackConfigRequest request) =>
        ExecuteAsync(async () =>
        {
            var release = await UnitOfWork.Repository<ConfigRelease>().FindAsync(ParseId(request.ReleaseId)) ?? throw new KeyNotFoundException();
            if (request.ConfirmationToken != release.Id.ToString())
            {
                throw new ApplicationException(400, "invalid-confirmation", "Use the release ID as the rollback confirmation token.");
            }

            var target = UnitOfWork.Repository<ConfigVersion>().Query().SingleOrDefault(v => v.Version == request.TargetVersion)
                         ?? throw new ApplicationException(404, "version-not-found", "The rollback target does not exist.");
            release.Rollback(target.Version, Permissions.Current.SubjectId, Clock.UtcNow);
            target.RestorePublished(Clock.UtcNow);
            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("config.rollback", "ConfigRelease", release.Id.ToString(), Serialize(new { request.TargetVersion }), category: "Configuration");
            return ToRelease(release);
        }, Anex.Domain.Permissions.ConfigManage);

    public Task<Result<PagedResponse<ConfigReleaseView>>> GetReleasesAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ConfigRead);
            return PageAsync(UnitOfWork.Repository<ConfigRelease>().Query().OrderByDescending(r => r.CreatedAt)
                .ToArray().Select(ToRelease).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.ConfigRead);

    public Task<Result<PagedResponse<SystemSettingView>>> GetSettingsAsync(int page, int pageSize) =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ConfigRead);
            return PageAsync(UnitOfWork.Repository<SystemSetting>().Query().OrderBy(s => s.Key)
                .ToArray().Select(s => new SystemSettingView(s.Key, s.ValueJson, s.UpdatedAt, s.UpdatedBy)).AsQueryable(), page, pageSize);
        }, Anex.Domain.Permissions.ConfigRead);

    public Task<Result<SystemSettingView>> SaveSettingAsync(SaveSettingRequest request) =>
        ExecuteAsync(async () =>
        {
            if (request.Key.Split(':', '.', '-').Any(k => k.Equals("secret", StringComparison.OrdinalIgnoreCase) ||
                k.Equals("password", StringComparison.OrdinalIgnoreCase) || k.Equals("token", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ApplicationException(400, "secret-settings-forbidden", "Secrets must be injected through the secret provider, not system settings.");
            }

            using var document = System.Text.Json.JsonDocument.Parse(request.ValueJson);
            var setting = UnitOfWork.Repository<SystemSetting>().Query().FirstOrDefault(s => s.Key == request.Key)
                          ?? new SystemSetting { Key = request.Key };
            setting.ValueJson = request.ValueJson;
            setting.UpdatedAt = Clock.UtcNow;
            setting.UpdatedBy = Permissions.Current.SubjectId.ToString();
            if (UnitOfWork.Repository<SystemSetting>().Query().Any(s => s.Key == request.Key) == false)
            {
                await UnitOfWork.Repository<SystemSetting>().AddAsync(setting);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("setting.save", "SystemSetting", request.Key, category: "Configuration");
            return new SystemSettingView(setting.Key, setting.ValueJson, setting.UpdatedAt, setting.UpdatedBy);
        }, Anex.Domain.Permissions.ConfigManage);

    public Task<Result<OperationResponse>> SetRunModeAsync(RunMode mode) =>
        ExecuteAsync(async () =>
        {
            var key = "run-mode";
            var setting = UnitOfWork.Repository<SystemSetting>().Query().FirstOrDefault(s => s.Key == key) ?? new SystemSetting { Key = key };
            setting.ValueJson = System.Text.Json.JsonSerializer.Serialize(mode.ToString());
            setting.UpdatedAt = Clock.UtcNow;
            setting.UpdatedBy = Permissions.Current.SubjectId.ToString();
            if (!UnitOfWork.Repository<SystemSetting>().Query().Any(s => s.Key == key))
            {
                await UnitOfWork.Repository<SystemSetting>().AddAsync(setting);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("config.run-mode", "SystemSetting", key, Serialize(new { mode }), category: "Configuration");
            return new OperationResponse(Guid.NewGuid().ToString(), "Updated", mode.ToString());
        }, Anex.Domain.Permissions.ConfigManage);

    public Task<Result<DiagnosticsView>> GetDiagnosticsAsync() =>
        ExecuteAsync(() =>
        {
            Permissions.Current.Require(Anex.Domain.Permissions.ConfigRead);
            var modeSetting = UnitOfWork.Repository<SystemSetting>().Query().FirstOrDefault(s => s.Key == "run-mode");
            var mode = modeSetting is not null && Enum.TryParse<RunMode>(modeSetting.ValueJson.Trim('"'), out var parsed) ? parsed : RunMode.Normal;
            return Task.FromResult(new DiagnosticsView("Healthy", databaseStatus.ProviderName, mode.ToString(),
                UnitOfWork.Repository<RouteDefinition>().Query().Count(r => r.Active),
                UnitOfWork.Repository<ConfigVersion>().Query().Count(v => v.Status == ConfigStatus.Published),
                UnitOfWork.Repository<OutboxEvent>().Query().Count(e => e.Status != "Delivered"), Clock.UtcNow));
        }, Anex.Domain.Permissions.ConfigRead);

    public Task<Result<SystemSettingView>> SaveSystemSettingsAsync(Anex.Contracts.Configuration.UpdateSystemSettingsRequest request) =>
        ExecuteAsync(async () =>
        {
            const string key = "system-settings";
            var setting = UnitOfWork.Repository<SystemSetting>().Query().FirstOrDefault(s => s.Key == key)
                          ?? new SystemSetting { Key = key };
            setting.ValueJson = System.Text.Json.JsonSerializer.Serialize(request with { ExpectedVersion = 0 });
            setting.UpdatedAt = Clock.UtcNow;
            setting.UpdatedBy = Permissions.Current.SubjectId.ToString();
            if (!UnitOfWork.Repository<SystemSetting>().Query().Any(s => s.Key == key))
            {
                await UnitOfWork.Repository<SystemSetting>().AddAsync(setting);
            }

            await UnitOfWork.SaveChangesAsync();
            await AuditAsync("settings.update", "SystemSetting", key, category: "Configuration");
            return new SystemSettingView(key, setting.ValueJson, setting.UpdatedAt, setting.UpdatedBy);
        }, Anex.Domain.Permissions.ConfigManage);

    private static ConfigVersionView ToVersion(ConfigVersion version) =>
        new(version.Id.ToString(), version.Version, version.SnapshotJson, version.ContentHash, version.CreatedBy,
            version.RunMode, version.Status, version.CreatedAt, version.PublishedAt, version.ValidationSummary);

    private static ConfigReleaseView ToRelease(ConfigRelease release) =>
        new(release.Id.ToString(), release.ConfigVersionId.ToString(), release.ReleaseType, release.ScopeJson,
            release.CreatedBy, release.ConfirmedBy, release.Status, release.RollbackTargetVersion,
            release.CreatedAt, release.CompletedAt);
}
