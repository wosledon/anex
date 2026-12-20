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
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;

namespace Anex.Contracts.Connector;

public enum ConnectorState
{
    Stopped,
    Starting,
    Running,
    Stopping,
    Faulted
}

public enum ConnectorTarget
{
    Copilot,
    ZCode,
    IdePlugin,
    DesktopAgent
}

public sealed record ConnectorConfiguration(
    [property: JsonPropertyName("gatewayBaseUrl")] string GatewayBaseUrl,
    [property: JsonPropertyName("target")] ConnectorTarget Target,
    [property: JsonPropertyName("listenAddress")] string ListenAddress = "127.0.0.1",
    [property: JsonPropertyName("listenPort")] int ListenPort = 8787,
    [property: JsonPropertyName("defaultModel")] string? DefaultModel = null,
    [property: JsonPropertyName("enabled")] bool Enabled = true,
    [property: JsonPropertyName("allowRemoteConnections")] bool AllowRemoteConnections = false);

public sealed record StartConnectorRequest(
    [property: JsonPropertyName("configuration")] ConnectorConfiguration Configuration);

public sealed record StopConnectorRequest(
    [property: JsonPropertyName("reason")] string? Reason = null);

public sealed record RestartConnectorRequest(
    [property: JsonPropertyName("configuration")] ConnectorConfiguration? Configuration = null,
    [property: JsonPropertyName("reason")] string? Reason = null);

public sealed record ConnectorStatusResponse(
    [property: JsonPropertyName("state")] ConnectorState State,
    [property: JsonPropertyName("listenAddress")] string ListenAddress,
    [property: JsonPropertyName("listenPort")] int ListenPort,
    [property: JsonPropertyName("target")] ConnectorTarget Target,
    [property: JsonPropertyName("startedAt")] DateTimeOffset? StartedAt,
    [property: JsonPropertyName("lastHeartbeatAt")] DateTimeOffset? LastHeartbeatAt,
    [property: JsonPropertyName("employeeId")] string? EmployeeId,
    [property: JsonPropertyName("orgNodeId")] string? OrgNodeId,
    [property: JsonPropertyName("deviceId")] string? DeviceId,
    [property: JsonPropertyName("accessTokenExpiresAt")] DateTimeOffset? AccessTokenExpiresAt,
    [property: JsonPropertyName("refreshTokenExpiresAt")] DateTimeOffset? RefreshTokenExpiresAt,
    [property: JsonPropertyName("lastError")] ConnectorError? LastError = null);

public sealed record ConnectorError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("retryable")] bool Retryable);

public sealed record ConnectorHealthResponse(
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("gatewayReachable")] bool GatewayReachable,
    [property: JsonPropertyName("identityProviderReachable")] bool IdentityProviderReachable,
    [property: JsonPropertyName("credentialStoreAvailable")] bool CredentialStoreAvailable,
    [property: JsonPropertyName("activeSessionCount")] int ActiveSessionCount,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt,
    [property: JsonPropertyName("checks")] IReadOnlyList<ConnectorDiagnosticCheck> Checks);

public sealed record ConnectorDiagnosticCheck(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("healthy")] bool Healthy,
    [property: JsonPropertyName("durationMilliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("message")] string? Message);

public sealed record ConnectorCapabilities(
    [property: JsonPropertyName("protocols")] IReadOnlyList<ModelProtocol> Protocols,
    [property: JsonPropertyName("supportsStreaming")] bool SupportsStreaming,
    [property: JsonPropertyName("supportsCancellation")] bool SupportsCancellation,
    [property: JsonPropertyName("supportsTokenRotation")] bool SupportsTokenRotation,
    [property: JsonPropertyName("supportsWorkspaceReporting")] bool SupportsWorkspaceReporting,
    [property: JsonPropertyName("loopbackOnly")] bool LoopbackOnly = true);

public sealed record ConnectorForwardRequest(
    [property: JsonPropertyName("protocol")] ModelProtocol Protocol,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("headers")] IReadOnlyDictionary<string, string> Headers,
    [property: JsonPropertyName("method")] string Method = "POST",
    [property: JsonPropertyName("body")] JsonElement? Body = null,
    [property: JsonPropertyName("cancellationId")] string? CancellationId = null);

public sealed record ConnectorForwardResponse(
    [property: JsonPropertyName("statusCode")] int StatusCode,
    [property: JsonPropertyName("headers")] IReadOnlyDictionary<string, string> Headers,
    [property: JsonPropertyName("body")] JsonElement? Body = null,
    [property: JsonPropertyName("streaming")] bool Streaming = false,
    [property: JsonPropertyName("traceId")] string? TraceId = null);

public sealed record ConnectorCancelRequest(
    [property: JsonPropertyName("cancellationId")] string CancellationId);

public sealed record ConnectorCancelResponse(
    [property: JsonPropertyName("cancellationId")] string CancellationId,
    [property: JsonPropertyName("cancelled")] bool Cancelled);

public sealed record ConnectorClientStatus(
    [property: JsonPropertyName("clientType")] ClientType ClientType,
    [property: JsonPropertyName("configured")] bool Configured,
    [property: JsonPropertyName("running")] bool Running,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("compatible")] bool Compatible,
    [property: JsonPropertyName("message")] string? Message = null);
