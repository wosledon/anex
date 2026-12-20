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

using System.Net;
using System.Text.Json;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Domain;
using Anex.Domain.Catalog;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Gateway;

public interface IModelInvocationService
{
    Task<Result<ModelInvocationOutcome>> InvokeAsync(ModelInvocationRequest request, CancellationToken cancellationToken = default);

    Task<Result<StreamingUsage>> CompleteStreamingAsync(ModelInvocationOutcome outcome, StreamingUsage usage,
        bool completed, bool cancelled, bool timedOut = false, CancellationToken cancellationToken = default);
}

public sealed record ModelInvocationRequest(
    string EndpointPath,
    ModelProtocol Protocol,
    JsonElement Body,
    bool Stream,
    string TraceId,
    string? IdempotencyKey,
    IReadOnlyDictionary<string, string> RequestHeaders,
    string? WorkspaceId = null,
    string? AgentId = null,
    string? ResourceId = null,
    string? ResourceVersion = null);

public sealed record ModelInvocationOutcome(
    Guid InvocationId,
    int StatusCode,
    string ContentType,
    HttpResponseMessage? Response,
    byte[]? Body,
    string? ErrorCode,
    string? ErrorMessage,
    string? ErrorType,
    ModelProtocol Protocol,
    string ModelCode,
    Func<StreamingUsage, bool, bool, bool, CancellationToken, Task<Result<StreamingUsage>>>? CompleteAsync = null);

public sealed record StreamingUsage(long InputTokens = 0, long OutputTokens = 0, long CachedInputTokens = 0,
    long ReasoningTokens = 0, long FirstTokenLatencyMs = 0);

public sealed record UpstreamRequest(
    Uri Endpoint,
    string Path,
    SupplierCredential? EnterpriseCredential,
    PersonalSupplier? PersonalSupplier,
    ModelProtocol Protocol,
    JsonElement Body,
    string UpstreamModelId,
    string TraceId,
    IReadOnlyDictionary<string, string> Headers);

public interface IUpstreamTransport
{
    Task<HttpResponseMessage> SendAsync(UpstreamRequest request, CancellationToken cancellationToken = default);
}

public interface IConcurrencyLimiter
{
    bool TryEnter(string key, int limit);

    void Exit(string key);
}

public interface ICircuitBreaker
{
    bool Allow(string key);

    void RecordSuccess(string key);

    void RecordFailure(string key);
}

public interface IIdempotencyStore
{
    Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default);

    Task StoreAsync(string key, byte[] body, TimeSpan lifetime, CancellationToken cancellationToken = default);
}

public sealed record ContentInspectionResult(bool Allowed, DataClassification Classification,
    string? Reason = null, string? RiskLevel = null);

public interface IContentSecurityInspector
{
    Task<ContentInspectionResult> InspectAsync(JsonElement body, CancellationToken cancellationToken = default);
}
