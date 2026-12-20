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

using System.Text.Json.Serialization;
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Configuration;
using Anex.Contracts.Employee;
using Anex.Contracts.Resources;
using Anex.Contracts.Security;
using Anex.Contracts.Telemetry;

namespace Anex.Contracts.Admin;

public sealed record AdminOverviewResponse(
    [property: JsonPropertyName("analytics")] CallAnalyticsSummary Analytics,
    [property: JsonPropertyName("topModels")] IReadOnlyList<ModelUsageSummary> TopModels,
    [property: JsonPropertyName("suppliers")] IReadOnlyList<SupplierSummary> Suppliers,
    [property: JsonPropertyName("resourceInsights")] ResourceUsageInsights ResourceInsights,
    [property: JsonPropertyName("alerts")] IReadOnlyList<AlertEvent> Alerts,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt);

public sealed record DeveloperPortalResponse(
    [property: JsonPropertyName("openApiUrl")] string OpenApiUrl,
    [property: JsonPropertyName("models")] IReadOnlyList<EmployeeModelSummary> Models,
    [property: JsonPropertyName("workloads")] IReadOnlyList<WorkloadIdentitySummary> Workloads,
    [property: JsonPropertyName("calls")] IReadOnlyList<CallDetail> Calls,
    [property: JsonPropertyName("commands")] IReadOnlyList<string> Commands,
    [property: JsonPropertyName("protocols")] IReadOnlyList<string> Protocols,
    [property: JsonPropertyName("protocolBoundary")] string ProtocolBoundary);

public sealed record SystemSettingsResponse(
    [property: JsonPropertyName("runtime")] RuntimeSettings Runtime,
    [property: JsonPropertyName("organizationSync")] OrganizationSyncSettings OrganizationSync,
    [property: JsonPropertyName("security")] SecuritySettings Security,
    [property: JsonPropertyName("notifications")] NotificationSettings Notifications,
    [property: JsonPropertyName("observability")] ObservabilitySettings Observability,
    [property: JsonPropertyName("keyManagement")] ExternalKeyManagementSettings KeyManagement,
    [property: JsonPropertyName("defaultCurrency")] string DefaultCurrency,
    [property: JsonPropertyName("version")] long Version);

public sealed record DiagnosticsResponse(
    [property: JsonPropertyName("serviceHealthy")] bool ServiceHealthy,
    [property: JsonPropertyName("configurationLoaded")] bool ConfigurationLoaded,
    [property: JsonPropertyName("activeVersion")] long ActiveVersion,
    [property: JsonPropertyName("instances")] IReadOnlyList<ConfigDiagnosticInstance> Instances,
    [property: JsonPropertyName("errors")] IReadOnlyList<string> Errors,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt,
    [property: JsonPropertyName("connectivityChecks")] IReadOnlyList<SystemDiagnosticCheck>? ConnectivityChecks = null,
    [property: JsonPropertyName("configurationValidation")] ConfigValidationResult? ConfigurationValidation = null,
    [property: JsonPropertyName("faultImpactAnalyses")] IReadOnlyList<FaultImpactAnalysis>? FaultImpactAnalyses = null,
    [property: JsonPropertyName("requestReplaySupported")] bool? RequestReplaySupported = null);

public sealed record SystemDiagnosticCheck(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("durationMilliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("message")] string? Message = null);

public sealed record FaultImpactAnalysis(
    [property: JsonPropertyName("analysisId")] string AnalysisId,
    [property: JsonPropertyName("objectType")] string ObjectType,
    [property: JsonPropertyName("objectId")] string ObjectId,
    [property: JsonPropertyName("affectedOrganizationIds")] IReadOnlyList<string> AffectedOrganizationIds,
    [property: JsonPropertyName("affectedModelIds")] IReadOnlyList<string> AffectedModelIds,
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt);
