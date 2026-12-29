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
// Modified to resolve the current session from the existing device-list API (2026-12-29).

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Configuration;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Api;

public sealed class AnexApiClient : IAnexApiClient
{
    public const string TraceHeader = Anex.Protocol.Http.HttpTraceHeaders.TraceId;

    private readonly HttpClient _httpClient;
    private readonly AnexClientOptions _options;
    private readonly ITokenService _tokenService;
    private readonly ILogger<AnexApiClient> _logger;

    public AnexApiClient(
        HttpClient httpClient,
        AnexClientOptions options,
        ITokenService tokenService,
        ILogger<AnexApiClient>? logger = null)
    {
        _httpClient = httpClient;
        _options = options;
        _tokenService = tokenService;
        _logger = logger ?? NullLogger<AnexApiClient>.Instance;
    }

    public async Task<ApiResponse<T>> SendAsync<T>(
        HttpMethod method,
        string path,
        object? body = null,
        CancellationToken cancellationToken = default)
    {
        var retry = true;
        while (true)
        {
            var traceId = TraceId.New();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(_options.RequestTimeout);
            using var request = new HttpRequestMessage(method, BuildUri(path));
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Add(TraceHeader, traceId.Value);
            request.Headers.Add("User-Agent", "Anex.Client/1.0");
            var accessToken = await _tokenService.GetAccessTokenAsync(cancellationToken: timeout.Token);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            if (body is not null)
            {
                request.Content = body is JsonElement json
                    ? new StringContent(json.GetRawText(), System.Text.Encoding.UTF8, "application/json")
                    : JsonContent.Create(body, options: ContractJson.DefaultOptions);
            }

            HttpResponseMessage response;
            try
            {
                response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            }
            catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("The Anex API request timed out.", exception);
            }

            using (response)
            {
                var responseTrace = ReadTraceId(response) ?? traceId;
                if (response.StatusCode == HttpStatusCode.Unauthorized && retry)
                {
                    retry = false;
                    await _tokenService.InvalidateAccessTokenAsync(timeout.Token);
                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var problem = await ReadProblemDetailsAsync(response, timeout.Token);
                    throw new ApiException((int)response.StatusCode, problem.Title, problem, null);
                }

                T? value = default;
                if (response.StatusCode != HttpStatusCode.NoContent && response.Content.Headers.ContentLength != 0)
                {
                    var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                    value = await JsonSerializer.DeserializeAsync<T>(stream, ContractJson.DefaultOptions, timeout.Token);
                }

                return new ApiResponse<T>
                {
                    Value = value,
                    StatusCode = (int)response.StatusCode,
                    TraceId = responseTrace,
                    Headers = response.Headers.ToDictionary(header => header.Key, header => header.Value.ToArray(), StringComparer.OrdinalIgnoreCase)
                };
            }
        }
    }

    public async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken = default) =>
        (await SendAsync<T>(HttpMethod.Get, path, cancellationToken: cancellationToken)).Value;

    public async Task<T?> PostAsync<T>(string path, object? body = null, CancellationToken cancellationToken = default) =>
        (await SendAsync<T>(HttpMethod.Post, path, body, cancellationToken)).Value;

    public async Task<DeviceSessionResponse?> GetCurrentSessionAsync(CancellationToken cancellationToken = default)
    {
        const int pageSize = 100;
        for (var page = 1; ; page++)
        {
            var sessions = await GetAsync<PagedResponse<DeviceSessionResponse>>(
                $"/api/v1/me/devices?page={page}&pageSize={pageSize}", cancellationToken);
            if (sessions is null)
            {
                return null;
            }

            var current = sessions.Items.FirstOrDefault(item => item.Session.IsCurrent);
            if (current is not null)
            {
                return current;
            }

            if (sessions.Items.Count == 0 || !sessions.HasNext)
            {
                return null;
            }
        }
    }

    public async Task ReportWorkspaceAsync(ContextHeartbeatPayload payload, CancellationToken cancellationToken = default) =>
        await PostAsync<JsonElement>("/v1/context/heartbeat", payload, cancellationToken);

    public async Task ReportWorkspaceChangedAsync(ContextChangedPayload payload, CancellationToken cancellationToken = default) =>
        await PostAsync<JsonElement>("/v1/context/changed", payload, cancellationToken);

    public async Task<EventBatchUploadResponse?> UploadEventsAsync(EventBatchUploadRequest request, CancellationToken cancellationToken = default) =>
        await PostAsync<EventBatchUploadResponse>("/v1/events/batch", request, cancellationToken);

    private Uri BuildUri(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var absolute) &&
            (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            if (absolute.Authority != _options.GatewayBaseUri.Authority || absolute.Scheme != _options.GatewayBaseUri.Scheme)
            {
                throw new ArgumentException("The API path must remain on the configured Anex gateway.");
            }

            return absolute;
        }

        return new Uri(new Uri(_options.GatewayBaseUri.AbsoluteUri.TrimEnd('/') + "/"), path.TrimStart('/'));
    }

    private static TraceId? ReadTraceId(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues(TraceHeader, out var values))
        {
            var value = values.FirstOrDefault();
            if (TraceId.TryParse(value, out var traceId))
            {
                return traceId;
            }
        }

        return null;
    }

    private static async Task<ProblemDetails> ReadProblemDetailsAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var problem = await JsonSerializer.DeserializeAsync<ProblemDetails>(
                await response.Content.ReadAsStreamAsync(cancellationToken),
                ContractJson.DefaultOptions,
                cancellationToken);
            if (problem is not null)
            {
                return problem;
            }
        }
        catch (JsonException)
        {
        }

        return ProblemDetails.Create(
            (int)response.StatusCode,
            response.ReasonPhrase ?? "Anex API request failed.",
            "about:blank",
            TraceId.New());
    }
}
