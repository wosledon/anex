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
// Modified to forward chunked request bodies that do not declare a content length (2026-12-29).

using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Configuration;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Connector;

public sealed class ConnectorEndpointHandler
{
    public const string ConnectorKeyHeader = "X-Anex-Connector-Key";

    private static readonly HashSet<string> AllowedPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/v1/models",
        "/v1/chat/completions",
        "/v1/responses",
        "/v1/messages",
        "/v1/embeddings",
        "/v1/rerank"
    };

    private static readonly HashSet<string> HopByHopHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Connection", "Keep-Alive", "Proxy-Authenticate", "Proxy-Authorization", "TE", "Trailer", "Transfer-Encoding", "Upgrade", "Host", "Content-Length"
    };

    private readonly HttpClient _upstreamClient;
    private readonly AnexClientOptions _options;
    private readonly ITokenService _tokenService;
    private readonly string _connectorKey;
    private readonly ILogger<ConnectorEndpointHandler> _logger;

    public ConnectorEndpointHandler(
        HttpClient upstreamClient,
        AnexClientOptions options,
        ITokenService tokenService,
        string connectorKey,
        ILogger<ConnectorEndpointHandler>? logger = null)
    {
        if (string.IsNullOrWhiteSpace(connectorKey))
        {
            throw new ArgumentException("A connector credential is required.", nameof(connectorKey));
        }

        _upstreamClient = upstreamClient;
        _options = options;
        _tokenService = tokenService;
        _connectorKey = connectorKey;
        _logger = logger ?? NullLogger<ConnectorEndpointHandler>.Instance;
    }

    public async Task HandleAsync(HttpContext context)
    {
        if (!ValidateHostAndOrigin(context))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (context.Request.Path == "/health")
        {
            if (context.Request.Method != HttpMethods.Get)
            {
                context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                return;
            }

            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new { status = "ok", connector = "anex-loopback", utcNow = DateTimeOffset.UtcNow });
            return;
        }

        if (!AllowedPaths.Contains(context.Request.Path.Value ?? string.Empty))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (context.Connection.RemoteIpAddress is { } remote && !IPAddress.IsLoopback(remote))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        var traceId = TraceId.New();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(_options.RequestTimeout);
        try
        {
            var accessToken = await AuthorizeAsync(context, timeout.Token);
            using var upstreamRequest = new HttpRequestMessage(ConvertMethod(context.Request.Method), BuildUpstreamUri(context.Request))
            {
                Content = CreateContent(context.Request)
            };
            upstreamRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            upstreamRequest.Headers.Add(AnexApiClient.TraceHeader, traceId.Value);
            CopyRequestHeaders(context.Request, upstreamRequest);

            using var upstreamResponse = await _upstreamClient.SendAsync(
                upstreamRequest,
                HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
            context.Response.StatusCode = (int)upstreamResponse.StatusCode;
            CopyResponseHeaders(upstreamResponse, context.Response);
            var isSse = upstreamResponse.Content.Headers.ContentType?.MediaType?.Contains("text/event-stream", StringComparison.OrdinalIgnoreCase) == true;
            if (isSse)
            {
                context.Response.Headers.CacheControl = "no-cache";
                context.Response.Headers["X-Accel-Buffering"] = "no";
            }

            await using var upstreamStream = await upstreamResponse.Content.ReadAsStreamAsync(timeout.Token);
            var buffer = new byte[81920];
            while (true)
            {
                var read = await upstreamStream.ReadAsync(buffer.AsMemory(0, buffer.Length), timeout.Token);
                if (read == 0)
                {
                    break;
                }

                await context.Response.Body.WriteAsync(buffer.AsMemory(0, read), timeout.Token);
                if (isSse)
                {
                    await context.Response.Body.FlushAsync(timeout.Token);
                }
            }

            if (isSse)
            {
                await context.Response.Body.FlushAsync(timeout.Token);
            }
        }
        catch (ConnectorAuthenticationException exception)
        {
            _logger.LogWarning(exception, "The connector rejected a request without a valid local credential.");
            await WriteProblemAsync(context.Response, StatusCodes.Status401Unauthorized, "A valid connector credential is required.", traceId, context.RequestAborted);
        }
        catch (AuthenticationRequiredException exception)
        {
            _logger.LogWarning(exception, "The connector rejected a request because Anex authentication is required.");
            await WriteProblemAsync(context.Response, StatusCodes.Status401Unauthorized, "Anex sign-in required.", traceId, context.RequestAborted);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Abort();
        }
        catch (OperationCanceledException)
        {
            await WriteProblemAsync(context.Response, StatusCodes.Status504GatewayTimeout, "The upstream request timed out.", traceId, CancellationToken.None);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "The connector could not reach the Anex gateway.");
            await WriteProblemAsync(context.Response, StatusCodes.Status502BadGateway, "The Anex gateway is unavailable.", traceId, CancellationToken.None);
        }
    }

    private static bool ValidateHostAndOrigin(HttpContext context)
    {
        var host = context.Request.Host;
        if (!host.HasValue || !IsLoopbackHost(host.Host))
        {
            return false;
        }

        var origins = context.Request.Headers["Origin"];
        if (origins.Count == 0)
        {
            return true;
        }

        if (origins.Count != 1
            || !Uri.TryCreate(origins[0], UriKind.Absolute, out var origin)
            || !string.Equals(origin.Scheme, context.Request.Scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(origin.Host, host.Host, StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrEmpty(origin.UserInfo)
            || origin.AbsolutePath != "/"
            || !string.IsNullOrEmpty(origin.Query)
            || !string.IsNullOrEmpty(origin.Fragment))
        {
            return false;
        }

        var requestPort = host.Port ?? (context.Request.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? 443 : 80);
        return origin.Port == requestPort;
    }

    private static bool IsLoopbackHost(string host)
    {
        var value = host.Trim('[', ']');
        return string.Equals(value, "localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(value, out var address) && IPAddress.IsLoopback(address);
    }

    private async Task<string> AuthorizeAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var connectorKey = context.Request.Headers[ConnectorKeyHeader].ToString();
        if (!string.IsNullOrEmpty(connectorKey) && SecureEquals(connectorKey, _connectorKey))
        {
            return await _tokenService.GetAccessTokenAsync(cancellationToken: cancellationToken);
        }

        if (AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization.ToString(), out var authorization)
            && string.Equals(authorization.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(authorization.Parameter))
        {
            var currentAccessToken = await _tokenService.GetAccessTokenAsync(cancellationToken: cancellationToken);
            if (SecureEquals(authorization.Parameter, currentAccessToken))
            {
                return currentAccessToken;
            }
        }

        throw new ConnectorAuthenticationException();
    }

    private static bool SecureEquals(string left, string right)
    {
        var leftHash = SHA256.HashData(Encoding.UTF8.GetBytes(left));
        var rightHash = SHA256.HashData(Encoding.UTF8.GetBytes(right));
        return CryptographicOperations.FixedTimeEquals(leftHash, rightHash);
    }

    private Uri BuildUpstreamUri(HttpRequest request)
    {
        var builder = new UriBuilder(_options.GatewayBaseUri)
        {
            Path = _options.GatewayBaseUri.AbsolutePath.TrimEnd('/') + request.Path.Value,
            Query = request.QueryString.Value ?? string.Empty
        };
        return builder.Uri;
    }

    private static HttpMethod ConvertMethod(string method) =>
        HttpMethods.IsGet(method) ? HttpMethod.Get
        : HttpMethods.IsPost(method) ? HttpMethod.Post
        : HttpMethods.IsPut(method) ? HttpMethod.Put
        : HttpMethods.IsPatch(method) ? HttpMethod.Patch
        : HttpMethods.IsDelete(method) ? HttpMethod.Delete
        : new HttpMethod(method.ToUpperInvariant());

    private static HttpContent? CreateContent(HttpRequest request)
    {
        if (request.ContentLength == 0
            || request.ContentLength is null && (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)))
        {
            return null;
        }

        var content = new StreamContent(request.Body);
        if (request.ContentType is not null)
        {
            content.Headers.ContentType = MediaTypeHeaderValue.Parse(request.ContentType);
        }

        return content;
    }

    private static void CopyRequestHeaders(HttpRequest request, HttpRequestMessage upstreamRequest)
    {
        foreach (var header in request.Headers)
        {
            if (HopByHopHeaders.Contains(header.Key)
                || header.Key.Equals("Authorization", StringComparison.OrdinalIgnoreCase)
                || header.Key.Equals(ConnectorKeyHeader, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!upstreamRequest.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
            {
                upstreamRequest.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
            }
        }
    }

    private static void CopyResponseHeaders(HttpResponseMessage upstreamResponse, HttpResponse response)
    {
        foreach (var header in upstreamResponse.Headers)
        {
            if (!HopByHopHeaders.Contains(header.Key))
            {
                response.Headers[header.Key] = header.Value.ToArray();
            }
        }

        foreach (var header in upstreamResponse.Content.Headers)
        {
            if (!HopByHopHeaders.Contains(header.Key))
            {
                response.Headers[header.Key] = header.Value.ToArray();
            }
        }
    }

    private static async Task WriteProblemAsync(
        HttpResponse response,
        int statusCode,
        string title,
        TraceId traceId,
        CancellationToken cancellationToken)
    {
        if (response.HasStarted)
        {
            return;
        }

        response.StatusCode = statusCode;
        response.ContentType = "application/problem+json";
        var problem = ProblemDetails.Create(statusCode, title, "about:blank", traceId);
        await response.WriteAsJsonAsync(problem, ContractJson.DefaultOptions, cancellationToken);
    }

    private sealed class ConnectorAuthenticationException : Exception
    {
        public ConnectorAuthenticationException() : base("The connector credential was missing or invalid.")
        {
        }
    }
}
