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
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Protocol.Http;
using Anex.Protocol.Json;
using Anex.Protocol.Streaming;

namespace Anex.Protocol.Adapters;

public abstract class NativeProtocolAdapter : IModelProtocolAdapter
{
    private readonly JsonSerializerOptions _jsonOptions;

    protected NativeProtocolAdapter(ModelProtocol protocol, bool anthropic = false)
    {
        Protocol = protocol;
        ContentType = new MediaTypeHeaderValue("application/json");
        _jsonOptions = anthropic ? AnexJsonOptions.Anthropic : AnexJsonOptions.OpenAi;
    }

    public ModelProtocol Protocol { get; }

    public MediaTypeHeaderValue ContentType { get; }

    public byte[] SerializeRequest<T>(T request) =>
        JsonSerializer.SerializeToUtf8Bytes(request, _jsonOptions);

    public T? DeserializeResponse<T>(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize<T>(json, _jsonOptions);
    }

    public abstract object? ParseStreamEvent(SseEvent sseEvent);

    public ProblemDetails MapError(int httpStatus, string responseBody, TraceId traceId, string? instance = null) =>
        ModelErrorMapper.Map(Protocol, httpStatus, responseBody, traceId, instance);

    public async Task<T> SendAsync<T>(
        HttpClient client,
        HttpMethod method,
        Uri endpoint,
        object request,
        TraceId traceId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        using var message = new HttpRequestMessage(method, endpoint)
        {
            Content = new ByteArrayContent(SerializeRequest(request))
        };
        message.Content.Headers.ContentType = ContentType;
        message.Headers.Add(HttpTraceHeaders.TraceId, traceId.ToString());

        using var response = await client.SendAsync(
            message,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken).ConfigureAwait(false);
        HttpTraceHeaders.Write(response, traceId);

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new ModelProtocolException(MapError(
                (int)response.StatusCode,
                body,
                traceId,
                endpoint.AbsolutePath));
        }

        return JsonSerializer.Deserialize<T>(body, _jsonOptions)
            ?? throw new ModelProtocolException(ProblemDetails.Create(
                502,
                "Model provider returned an invalid response",
                "https://anex.example/problems/invalid-provider-response",
                traceId,
                "The model provider returned an empty response.",
                endpoint.AbsolutePath,
                "invalid_provider_response"));
    }

    public async IAsyncEnumerable<object?> ReadStreamAsync(
        HttpContent content,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        await foreach (var sseEvent in SseStreamReader.ReadAsync(content, cancellationToken).ConfigureAwait(false))
        {
            yield return ParseStreamEvent(sseEvent);
        }
    }

    protected static T Deserialize<T>(string json, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<T>(json, options)
            ?? throw new JsonException("The protocol event did not contain a JSON object.");

    protected static string? ReadEventType(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
            ? type.GetString()
            : null;
    }

    protected static Encoding Utf8 => Encoding.UTF8;
}
