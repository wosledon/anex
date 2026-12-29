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
// Modified to preserve configured upstream query strings when joining paths (2026-12-29).

using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Anex.Application.Catalog;
using Anex.Application.Common;
using Anex.Application.Gateway;
using Anex.Contracts.Catalog;
using Anex.Core.Primitives;
using Anex.Domain.Catalog;
using Anex.Protocol.Adapters;
using Anex.Protocol.Http;
using Microsoft.Extensions.Logging;

namespace Anex.Infrastructure.External;

public sealed class UpstreamTransport(PinnedUpstreamClient upstream, ISecretProtector secrets,
    ISecretProvider secretProvider, IOutboundEndpointPolicy endpointPolicy, ILogger logger) : IUpstreamTransport, IAuxiliaryUpstreamTransport, ISupplierProbe
{
    public async Task<HttpResponseMessage> SendAsync(UpstreamRequest request, CancellationToken cancellationToken = default)
    {
        OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback);
        var protocol = DtoMappingBridge.ToContract(request.Protocol);
        var adapter = ModelProtocolAdapterFactory.Create(protocol);
        var json = JsonNode.Parse(request.Body.GetRawText()) as JsonObject
                   ?? throw new ArgumentException("The native request must be a JSON object.");
        json["model"] = request.UpstreamModelId;
        var body = JsonSerializer.SerializeToUtf8Bytes(json, Anex.Protocol.Json.AnexJsonOptions.ForProtocol(protocol));
        using var message = new HttpRequestMessage(HttpMethod.Post, BuildEndpoint(request.Endpoint, request.Path))
        {
            Content = new ByteArrayContent(body)
        };
        message.Content.Headers.ContentType = adapter.ContentType;
        message.Headers.Add(HttpTraceHeaders.TraceId, request.TraceId);
        CopySafeHeaders(message, request.Headers);
        await ApplyAuthenticationAsync(message, request, cancellationToken);
        var client = upstream.Client;
        var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.Headers.Add(HttpTraceHeaders.TraceId, request.TraceId);
        logger.LogInformation("Forwarded model request trace {TraceId} protocol {Protocol} status {Status}",
            request.TraceId, protocol, (int)response.StatusCode);
        return response;
    }

    public async Task<HttpResponseMessage> SendAsync(AuxiliaryUpstreamRequest request, CancellationToken cancellationToken = default)
    {
        OutboundEndpointValidator.Validate(request.Endpoint, endpointPolicy.AllowLoopback);
        using var message = new HttpRequestMessage(request.Method, BuildEndpoint(request.Endpoint, request.Path));
        if (request.FileContent is not null)
        {
            var multipart = new MultipartFormDataContent();
            var fileContent = new StreamContent(request.FileContent);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(request.FileContentType ?? "application/octet-stream");
            multipart.Add(fileContent, "file", request.FileName ?? "upload.bin");
            multipart.Add(new StringContent(request.FilePurpose ?? "batch"), "purpose");
            message.Content = multipart;
        }
        else if (request.Body is { } body)
        {
            var content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body,
                Anex.Protocol.Json.AnexJsonOptions.OpenAi));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            message.Content = content;
        }

        message.Headers.Add(HttpTraceHeaders.TraceId, request.TraceId);
        CopySafeHeaders(message, request.Headers);
        var secret = await ResolveSecretAsync(request.Credential.EncryptedSecret, request.Credential.SecretReference, cancellationToken);
        ApplyAuthentication(message, secret, request.Credential.AuthenticationMode, request.Protocol);
        var response = await upstream.Client
            .SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.Headers.TryAddWithoutValidation(HttpTraceHeaders.TraceId, request.TraceId);
        logger.LogInformation("Forwarded auxiliary request trace {TraceId} method {Method} status {Status}",
            request.TraceId, request.Method.Method, (int)response.StatusCode);
        return response;
    }

    public async Task<SupplierHealthResponse> ProbeAsync(Supplier supplier, SupplierCredential credential,
        CancellationToken cancellationToken = default)
    {
        OutboundEndpointValidator.Validate(credential.Endpoint, endpointPolicy.AllowLoopback);
        var secret = await ResolveSecretAsync(credential.EncryptedSecret, credential.SecretReference, cancellationToken);
        var endpoint = BuildEndpoint(credential.Endpoint, supplier.Protocol == Anex.Domain.ModelProtocol.AnthropicMessages ? "/v1/models" : "/models");
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        ApplyAuthentication(request, secret, credential.AuthenticationMode, supplier.Protocol);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var response = await upstream.Client.SendAsync(request, cancellationToken);
            supplier.SetHealth(response.IsSuccessStatusCode, response.IsSuccessStatusCode ? 0 : 1,
                timer.ElapsedMilliseconds, DateTimeOffset.UtcNow);
            return new SupplierHealthResponse(supplier.Id.ToString(), response.IsSuccessStatusCode, DateTimeOffset.UtcNow,
                timer.ElapsedMilliseconds, response.IsSuccessStatusCode ? 0 : 1,
                response.IsSuccessStatusCode ? "Connection succeeded." : "The supplier rejected the health probe.");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            supplier.SetHealth(false, 1, timer.ElapsedMilliseconds, DateTimeOffset.UtcNow);
            return new SupplierHealthResponse(supplier.Id.ToString(), false, DateTimeOffset.UtcNow,
                timer.ElapsedMilliseconds, 1, "The supplier is unreachable.");
        }
    }

    public async Task<SupplierHealthResponse> ProbeAsync(PersonalSupplier supplier, CancellationToken cancellationToken = default)
    {
        OutboundEndpointValidator.Validate(supplier.Endpoint, endpointPolicy.AllowLoopback);
        var secret = await secrets.UnprotectAsync(supplier.EncryptedSecret, cancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            BuildEndpoint(supplier.Endpoint, supplier.Protocol == Anex.Domain.ModelProtocol.AnthropicMessages ? "/v1/models" : "/models"));
        ApplyAuthentication(request, secret, supplier.AuthenticationMode.ToString(), supplier.Protocol);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var response = await upstream.Client.SendAsync(request, cancellationToken);
            return new SupplierHealthResponse(supplier.Id.ToString(), response.IsSuccessStatusCode, DateTimeOffset.UtcNow,
                timer.ElapsedMilliseconds, response.IsSuccessStatusCode ? 0 : 1,
                response.IsSuccessStatusCode ? "Connection succeeded." : "The supplier rejected the health probe.");
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            return new SupplierHealthResponse(supplier.Id.ToString(), false, DateTimeOffset.UtcNow,
                timer.ElapsedMilliseconds, 1, "The supplier is unreachable.");
        }
    }

    private async Task ApplyAuthenticationAsync(HttpRequestMessage message, UpstreamRequest request, CancellationToken cancellationToken)
    {
        if (request.EnterpriseCredential is { } credential)
        {
            var secret = await ResolveSecretAsync(credential.EncryptedSecret, credential.SecretReference, cancellationToken);
            ApplyAuthentication(message, secret, credential.AuthenticationMode, request.Protocol);
        }
        else if (request.PersonalSupplier is { } personal)
        {
            var secret = await secrets.UnprotectAsync(personal.EncryptedSecret, cancellationToken);
            ApplyAuthentication(message, secret, personal.AuthenticationMode.ToString(), request.Protocol);
        }
    }

    private static void ApplyAuthentication(HttpRequestMessage request, string? secret, string authenticationMode, Anex.Domain.ModelProtocol protocol)
    {
        if (string.IsNullOrWhiteSpace(secret) || authenticationMode.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (protocol == Anex.Domain.ModelProtocol.AnthropicMessages || authenticationMode.Contains("ApiKey", StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Add("x-api-key", secret);
            request.Headers.Add("anthropic-version", "2023-06-01");
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        }
    }

    private async Task<string?> ResolveSecretAsync(string encryptedSecret, string? reference, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(reference))
        {
            var resolved = await secretProvider.GetSecretAsync(reference, cancellationToken);
            if (!string.IsNullOrWhiteSpace(resolved))
            {
                return resolved;
            }
        }

        return string.IsNullOrWhiteSpace(encryptedSecret) ? null : await secrets.UnprotectAsync(encryptedSecret, cancellationToken);
    }

    private static void CopySafeHeaders(HttpRequestMessage message, IReadOnlyDictionary<string, string> headers)
    {
        foreach (var header in headers)
        {
            if (header.Key.Equals("anthropic-version", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("anthropic-beta", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("idempotency-key", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("accept", StringComparison.OrdinalIgnoreCase) ||
                header.Key.Equals("user-agent", StringComparison.OrdinalIgnoreCase))
            {
                message.Headers.Add(header.Key, header.Value);
            }
        }
    }

    private static Uri BuildEndpoint(Uri endpoint, string path)
    {
        var basePath = endpoint.AbsolutePath.TrimEnd('/');
        if (basePath.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) && path.StartsWith("/v1/", StringComparison.OrdinalIgnoreCase))
        {
            path = path[3..];
        }

        var builder = new UriBuilder(endpoint)
        {
            Path = basePath + path,
            Fragment = string.Empty
        };
        return builder.Uri;
    }
}

public static class DtoMappingBridge
{
    public static ModelProtocol ToContract(Anex.Domain.ModelProtocol protocol) => protocol switch
    {
        Anex.Domain.ModelProtocol.OpenAiCompletions => ModelProtocol.OpenAiChatCompletions,
        Anex.Domain.ModelProtocol.OpenAiResponses => ModelProtocol.OpenAiResponses,
        Anex.Domain.ModelProtocol.AnthropicMessages => ModelProtocol.AnthropicMessages,
        Anex.Domain.ModelProtocol.Embeddings => ModelProtocol.Embeddings,
        Anex.Domain.ModelProtocol.Rerank => ModelProtocol.Rerank,
        _ => throw new ArgumentOutOfRangeException(nameof(protocol))
    };
}
