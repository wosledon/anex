// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using System.Text.Json;
using System.Text.Json.Serialization;
using Anex.Contracts.Common;
using Anex.Contracts.Security;

namespace Anex.Contracts.Configuration;

public enum OperatingMode
{
    Normal,
    Maintenance,
    ReadOnly,
    Degraded,
    Emergency
}

public enum ConfigReleaseStatus
{
    Draft,
    Validating,
    Ready,
    Canary,
    Published,
    Failed,
    RolledBack
}

public enum ConfigValidationStatus
{
    Valid,
    Invalid,
    Warnings
}

public sealed record SystemSettings(
    [property: JsonPropertyName("runtime")] RuntimeSettings Runtime,
    [property: JsonPropertyName("organizationSync")] OrganizationSyncSettings OrganizationSync,
    [property: JsonPropertyName("security")] SecuritySettings Security,
    [property: JsonPropertyName("notifications")] NotificationSettings Notifications,
    [property: JsonPropertyName("observability")] ObservabilitySettings Observability,
    [property: JsonPropertyName("keyManagement")] ExternalKeyManagementSettings KeyManagement,
    [property: JsonPropertyName("defaultCurrency")] string DefaultCurrency,
    [property: JsonPropertyName("version")] long Version);

public sealed record RuntimeSettings(
    [property: JsonPropertyName("internalBaseUrl")] string InternalBaseUrl,
    [property: JsonPropertyName("logLevel")] string LogLevel,
    [property: JsonPropertyName("featureFlags")] IReadOnlyDictionary<string, bool> FeatureFlags,
    [property: JsonPropertyName("debugMode")] bool DebugMode,
    [property: JsonPropertyName("operatingMode")] OperatingMode OperatingMode);

public sealed record OrganizationSyncSettings(
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("frequency")] string Frequency,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("authenticationMethod")] string AuthenticationMethod,
    [property: JsonPropertyName("credentialReference")] string? CredentialReference,
    [property: JsonPropertyName("retryPolicy")] string RetryPolicy,
    [property: JsonPropertyName("conflictResolution")] Anex.Contracts.Identity.OrganizationConflictResolution ConflictResolution,
    [property: JsonPropertyName("enabled")] bool Enabled);

public sealed record SecuritySettings(
    [property: JsonPropertyName("secretProtection")] string SecretProtection,
    [property: JsonPropertyName("retention")] RetentionPolicy Retention,
    [property: JsonPropertyName("accessTokenMinutes")] int AccessTokenMinutes,
    [property: JsonPropertyName("refreshTokenHours")] int RefreshTokenHours,
    [property: JsonPropertyName("defaultClassification")] DataClassification DefaultClassification);

public sealed record NotificationSettings(
    [property: JsonPropertyName("channels")] IReadOnlyList<NotificationChannelConfiguration> Channels,
    [property: JsonPropertyName("defaultRecipientEmployeeIds")] IReadOnlyList<string> DefaultRecipientEmployeeIds);

public sealed record NotificationChannelConfiguration(
    [property: JsonPropertyName("type")] NotificationChannelType Type,
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("configurationReference")] string ConfigurationReference,
    [property: JsonPropertyName("recipientEmployeeIds")] IReadOnlyList<string> RecipientEmployeeIds);

public sealed record ObservabilitySettings(
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("otlpEndpoint")] string? OtlpEndpoint,
    [property: JsonPropertyName("metricPushIntervalSeconds")] int MetricPushIntervalSeconds);

public sealed record ExternalKeyManagementSettings(
    [property: JsonPropertyName("provider")] string Provider,
    [property: JsonPropertyName("enabled")] bool Enabled,
    [property: JsonPropertyName("credentialReference")] string? CredentialReference,
    [property: JsonPropertyName("accessPolicy")] string? AccessPolicy);

public sealed record UpdateSystemSettingsRequest(
    [property: JsonPropertyName("runtime")] RuntimeSettings Runtime,
    [property: JsonPropertyName("organizationSync")] OrganizationSyncSettings OrganizationSync,
    [property: JsonPropertyName("security")] SecuritySettings Security,
    [property: JsonPropertyName("notifications")] NotificationSettings Notifications,
    [property: JsonPropertyName("observability")] ObservabilitySettings Observability,
    [property: JsonPropertyName("keyManagement")] ExternalKeyManagementSettings KeyManagement,
    [property: JsonPropertyName("defaultCurrency")] string DefaultCurrency,
    [property: JsonPropertyName("expectedVersion")] long ExpectedVersion);

public sealed record ConfigVersion(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("version")] long Version,
    [property: JsonPropertyName("configurationType")] string ConfigurationType,
    [property: JsonPropertyName("status")] ConfigReleaseStatus Status,
    [property: JsonPropertyName("contentHash")] string ContentHash,
    [property: JsonPropertyName("createdBy")] string CreatedBy,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("description")] string? Description);

public sealed record ConfigVersionDetail(
    [property: JsonPropertyName("version")] ConfigVersion Version,
    [property: JsonPropertyName("content")] IReadOnlyDictionary<string, JsonElement> Content,
    [property: JsonPropertyName("parentVersionId")] string? ParentVersionId);

public sealed record CreateConfigVersionRequest(
    [property: JsonPropertyName("configurationType")] string ConfigurationType,
    [property: JsonPropertyName("parentVersionId")] string? ParentVersionId,
    [property: JsonPropertyName("content")] IReadOnlyDictionary<string, JsonElement> Content,
    [property: JsonPropertyName("description")] string? Description);

public sealed record ConfigDiff(
    [property: JsonPropertyName("fromVersion")] long FromVersion,
    [property: JsonPropertyName("toVersion")] long ToVersion,
    [property: JsonPropertyName("changes")] IReadOnlyList<ConfigChange> Changes);

public sealed record ConfigChange(
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("changeType")] string ChangeType,
    [property: JsonPropertyName("before")] JsonElement? Before,
    [property: JsonPropertyName("after")] JsonElement? After);

public sealed record ConfigValidationResult(
    [property: JsonPropertyName("status")] ConfigValidationStatus Status,
    [property: JsonPropertyName("syntaxValid")] bool SyntaxValid,
    [property: JsonPropertyName("referencesValid")] bool ReferencesValid,
    [property: JsonPropertyName("conflictFree")] bool ConflictFree,
    [property: JsonPropertyName("issues")] IReadOnlyList<ConfigValidationIssue> Issues);

public sealed record ConfigValidationIssue(
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("message")] string Message);

public sealed record ConfigReleaseTarget(
    [property: JsonPropertyName("organizationNodeIds")] IReadOnlyList<string> OrganizationNodeIds,
    [property: JsonPropertyName("employeeIds")] IReadOnlyList<string> EmployeeIds,
    [property: JsonPropertyName("modelIds")] IReadOnlyList<string> ModelIds,
    [property: JsonPropertyName("trafficPercent")] decimal TrafficPercent);

public sealed record ConfigRelease(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("configVersionId")] string ConfigVersionId,
    [property: JsonPropertyName("version")] long Version,
    [property: JsonPropertyName("status")] ConfigReleaseStatus Status,
    [property: JsonPropertyName("target")] ConfigReleaseTarget Target,
    [property: JsonPropertyName("createdBy")] string CreatedBy,
    [property: JsonPropertyName("confirmedBy")] string? ConfirmedBy,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("publishedAt")] DateTimeOffset? PublishedAt,
    [property: JsonPropertyName("rolledBackFromReleaseId")] string? RolledBackFromReleaseId = null,
    [property: JsonPropertyName("errorSummary")] string? ErrorSummary = null);

public sealed record PublishConfigRequest(
    [property: JsonPropertyName("configVersionId")] string ConfigVersionId,
    [property: JsonPropertyName("target")] ConfigReleaseTarget Target,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken,
    [property: JsonPropertyName("canaryDurationMinutes")] int CanaryDurationMinutes = 0);

public sealed record RollbackConfigRequest(
    [property: JsonPropertyName("releaseId")] string ReleaseId,
    [property: JsonPropertyName("targetVersion")] long TargetVersion,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("confirmationToken")] string ConfirmationToken);

public sealed record ConfigDiagnostic(
    [property: JsonPropertyName("serviceHealthy")] bool ServiceHealthy,
    [property: JsonPropertyName("configurationLoaded")] bool ConfigurationLoaded,
    [property: JsonPropertyName("activeVersion")] long ActiveVersion,
    [property: JsonPropertyName("instances")] IReadOnlyList<ConfigDiagnosticInstance> Instances,
    [property: JsonPropertyName("errors")] IReadOnlyList<string> Errors,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt);

public sealed record ConfigDiagnosticInstance(
    [property: JsonPropertyName("instanceId")] string InstanceId,
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("activeVersion")] long ActiveVersion,
    [property: JsonPropertyName("lastHeartbeatAt")] DateTimeOffset LastHeartbeatAt);
