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

using System.Net.Http.Headers;
using System.Text.Json;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Protocol.Http;
using Anex.Protocol.Streaming;

namespace Anex.Protocol.Adapters;

public interface IModelProtocolAdapter
{
    ModelProtocol Protocol { get; }

    MediaTypeHeaderValue ContentType { get; }

    byte[] SerializeRequest<T>(T request);

    T? DeserializeResponse<T>(string json);

    object? ParseStreamEvent(SseEvent sseEvent);

    ProblemDetails MapError(int httpStatus, string responseBody, TraceId traceId, string? instance = null);

    Task<T> SendAsync<T>(
        HttpClient client,
        HttpMethod method,
        Uri endpoint,
        object request,
        TraceId traceId,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<object?> ReadStreamAsync(
        HttpContent content,
        CancellationToken cancellationToken = default);
}
