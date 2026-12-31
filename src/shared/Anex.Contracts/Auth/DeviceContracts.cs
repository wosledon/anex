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
// Modified to distinguish unknown MFA coverage from measured zero coverage (2026-12-31).

using System.Text.Json.Serialization;

namespace Anex.Contracts.Auth;

public enum DeviceStatus
{
    Active,
    Revoked,
    Blocked,
    Expired
}

public sealed record DeviceSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("clientType")] ClientType ClientType,
    [property: JsonPropertyName("operatingSystem")] string? OperatingSystem,
    [property: JsonPropertyName("clientVersion")] string? ClientVersion,
    [property: JsonPropertyName("status")] DeviceStatus Status,
    [property: JsonPropertyName("firstSeenAt")] DateTimeOffset FirstSeenAt,
    [property: JsonPropertyName("lastSeenAt")] DateTimeOffset LastSeenAt,
    [property: JsonPropertyName("isCurrent")] bool IsCurrent = false);

public sealed record SessionSummary(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("employeeId")] string EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string OrgNodeId,
    [property: JsonPropertyName("deviceId")] string DeviceId,
    [property: JsonPropertyName("clientType")] ClientType ClientType,
    [property: JsonPropertyName("scope")] string Scope,
    [property: JsonPropertyName("authenticationMethods")] IReadOnlyList<string> AuthenticationMethods,
    [property: JsonPropertyName("issuedAt")] DateTimeOffset IssuedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset ExpiresAt,
    [property: JsonPropertyName("lastActivityAt")] DateTimeOffset LastActivityAt,
    [property: JsonPropertyName("status")] TokenStatus Status,
    [property: JsonPropertyName("isCurrent")] bool IsCurrent = false);

public sealed record DeviceSessionResponse(
    [property: JsonPropertyName("device")] DeviceSummary Device,
    [property: JsonPropertyName("session")] SessionSummary Session);

public sealed record SessionHeartbeatRequest(
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("clientVersion")] string? ClientVersion = null,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset? OccurredAt = null);

public sealed record SessionHeartbeatResponse(
    [property: JsonPropertyName("sessionId")] string SessionId,
    [property: JsonPropertyName("lastActivityAt")] DateTimeOffset LastActivityAt,
    [property: JsonPropertyName("serverTime")] DateTimeOffset ServerTime);

public sealed record DeviceSecurityMetrics(
    [property: JsonPropertyName("automaticRefreshCount")] long AutomaticRefreshCount,
    [property: JsonPropertyName("replayDetectionCount")] long ReplayDetectionCount,
    [property: JsonPropertyName("forcedRevocationCount")] long ForcedRevocationCount,
    [property: JsonPropertyName("failedLoginCount")] long FailedLoginCount,
    [property: JsonPropertyName("mfaCoverage")] decimal? MfaCoverage);
