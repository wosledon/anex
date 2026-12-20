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

using System.Text.Json;
using Anex.Application.Common;
using Anex.Application.Configuration;
using Anex.Contracts.Admin;
using Anex.Contracts.Configuration;
using Anex.Contracts.Security;
using Anex.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Gateway.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class AdminConfigController(IConfigurationService configurations, IConfiguration configuration) : ApiControllerBase
{
    [HttpGet("admin/config-releases/versions")]
    public Task<ActionResult> VersionsAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(configurations.GetVersionsAsync(page, pageSize), AdminContractMapper.ToConfigVersion);

    [HttpGet("admin/config-releases/versions/{id}")]
    public async Task<ActionResult> VersionAsync(string id)
    {
        var result = await configurations.GetVersionsAsync(1, 500);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var version = result.Value.Items.SingleOrDefault(v => v.Id == id);
        if (version is null)
        {
            return NotFound();
        }

        using var document = JsonDocument.Parse(version.SnapshotJson);
        var content = document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone());
        return Ok(new ConfigVersionDetail(AdminContractMapper.ToConfigVersion(version), content, null));
    }

    [HttpPost("admin/config-releases/versions")]
    public Task<ActionResult> CreateVersionAsync(CreateConfigVersionRequest request) => Mapped(
        configurations.CreateVersionAsync(new SaveConfigVersionRequest(0, JsonSerializer.Serialize(request.Content), RunMode.Normal)),
        AdminContractMapper.ToConfigVersion);

    [HttpPost("admin/config-releases/versions/{id}/validate")]
    public Task<ActionResult> ValidateAsync(string id) => Mapped(
        configurations.ValidateVersionAsync(id),
        value => new ConfigValidationResult(value.ValidationSummary?.Contains("failed", StringComparison.OrdinalIgnoreCase) == true
            ? ConfigValidationStatus.Invalid : ConfigValidationStatus.Valid, true, true, true, []));

    [HttpGet("admin/config-releases/diff")]
    public async Task<ActionResult> DiffAsync([FromQuery] string id, [FromQuery] string targetId)
    {
        var result = await configurations.DiffVersionsAsync(id, targetId);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        using var document = JsonDocument.Parse(result.Value);
        var changes = document.RootElement.EnumerateArray().Select(item => new ConfigChange(
            item.GetProperty("path").GetString()!, "Modified",
            item.TryGetProperty("before", out var before) ? before.Clone() : null,
            item.TryGetProperty("after", out var after) ? after.Clone() : null)).ToArray();
        return Ok(new ConfigDiff(0, 0, changes));
    }

    [HttpPost("admin/config-releases/publish")]
    public Task<ActionResult> PublishAsync(Anex.Contracts.Configuration.PublishConfigRequest request) => Mapped(
        configurations.PublishAsync(new Application.Configuration.PublishConfigRequest(request.ConfigVersionId,
            request.Target.TrafficPercent < 100 ? "Canary" : "Full", JsonSerializer.Serialize(request.Target), request.ConfirmationToken)),
        AdminContractMapper.ToConfigRelease);

    [HttpPost("admin/config-releases/rollback")]
    public Task<ActionResult> RollbackAsync(Anex.Contracts.Configuration.RollbackConfigRequest request) => Mapped(
        configurations.RollbackAsync(new Application.Configuration.RollbackConfigRequest(request.ReleaseId,
            (int)request.TargetVersion, request.ConfirmationToken)), AdminContractMapper.ToConfigRelease);

    [HttpGet("admin/config-releases")]
    public Task<ActionResult> ReleasesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        MappedPage(configurations.GetReleasesAsync(page, pageSize), AdminContractMapper.ToConfigRelease);

    [HttpGet("admin/settings")]
    [ProducesResponseType(typeof(SystemSettingsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> SettingsAsync()
    {
        var result = await configurations.GetSettingsAsync(1, 500);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var stored = result.Value.Items.FirstOrDefault(s => s.Key == "system-settings");
        if (stored is not null)
        {
            try { return Ok(ToSystemSettingsResponse(JsonSerializer.Deserialize<SystemSettings>(stored.ValueJson) ?? DefaultSettings())); }
            catch (JsonException) { }
        }

        return Ok(ToSystemSettingsResponse(DefaultSettings()));
    }

    [HttpPut("admin/settings")]
    [ProducesResponseType(typeof(SystemSettingsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> SaveSettingsAsync(UpdateSystemSettingsRequest request)
    {
        var result = await configurations.SaveSystemSettingsAsync(request);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var mode = request.Runtime.OperatingMode switch
        {
            OperatingMode.Maintenance => RunMode.Maintenance,
            OperatingMode.ReadOnly => RunMode.ReadOnly,
            OperatingMode.Degraded => RunMode.Degraded,
            OperatingMode.Emergency => RunMode.Emergency,
            _ => RunMode.Normal
        };
        var modeResult = await configurations.SetRunModeAsync(mode);
        return modeResult.IsSuccess ? Ok(ToSystemSettingsResponse(request, request.ExpectedVersion)) : Handle(modeResult);
    }

    [HttpPost("admin/config-releases/run-mode")]
    public Task<ActionResult> SetRunModeAsync(RuntimeSettings runtime) => Handle(configurations.SetRunModeAsync(ToRunMode(runtime.OperatingMode)));

    [HttpGet("admin/config-releases/diagnostics")]
    [ProducesResponseType(typeof(DiagnosticsResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult> DiagnosticsAsync()
    {
        var result = await configurations.GetDiagnosticsAsync();
        if (result.IsFailure)
        {
            return Handle(result);
        }

        var value = result.Value;
        return Ok(new DiagnosticsResponse(true, true, value.PublishedConfigCount,
            [new ConfigDiagnosticInstance(Environment.MachineName, true, value.PublishedConfigCount, value.CheckedAt)],
            [], value.CheckedAt));
    }

    private static SystemSettingsResponse ToSystemSettingsResponse(SystemSettings settings) =>
        new(settings.Runtime, settings.OrganizationSync, settings.Security, settings.Notifications,
            settings.Observability, settings.KeyManagement, settings.DefaultCurrency, settings.Version);

    private static SystemSettingsResponse ToSystemSettingsResponse(UpdateSystemSettingsRequest settings, long version) =>
        new(settings.Runtime, settings.OrganizationSync, settings.Security, settings.Notifications,
            settings.Observability, settings.KeyManagement, settings.DefaultCurrency, version);

    private SystemSettings DefaultSettings() => new(
        new RuntimeSettings(configuration["Runtime:InternalBaseUrl"] ?? "http://127.0.0.1:5080", "Information", new Dictionary<string, bool>(), false, OperatingMode.Normal),
        new OrganizationSyncSettings(configuration["OrganizationSync:Source"] ?? "HrApi", "Daily", "Enterprise", "Bearer", null,
            "ExponentialBackoff", Anex.Contracts.Identity.OrganizationConflictResolution.AuthoritativeSourceWins, false),
        new SecuritySettings("DataProtection", new RetentionPolicy("None", "None", 30, 365, null), 15, 8, Anex.Contracts.Security.DataClassification.Internal),
        new NotificationSettings([], []), new ObservabilitySettings(false, configuration["Observability:OtlpEndpoint"], 5),
        new ExternalKeyManagementSettings("None", false, null, null), "CNY", 1);

    private static RunMode ToRunMode(OperatingMode mode) => mode switch
    {
        OperatingMode.Maintenance => RunMode.Maintenance,
        OperatingMode.ReadOnly => RunMode.ReadOnly,
        OperatingMode.Degraded => RunMode.Degraded,
        OperatingMode.Emergency => RunMode.Emergency,
        _ => RunMode.Normal
    };
}
