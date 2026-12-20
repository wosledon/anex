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

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Anex.Application.Iam;
using Anex.Contracts.Common;
using Anex.Core.Primitives;
using Anex.Protocol.Http;
using Serilog;
using Serilog.Context;
using ApplicationException = Anex.Application.Common.ApplicationException;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Middleware;

public sealed class RequestTraceMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var traceId = HttpTraceHeaders.ReadOrCreate(context);
        context.Request.Headers[HttpTraceHeaders.TraceId] = traceId.ToString();
        HttpTraceHeaders.Write(context, traceId);
        context.Response.Headers["X-API-Version"] = "1.0";
        var requestedVersion = context.Request.Headers["api-version"].ToString();
        if (!string.IsNullOrWhiteSpace(requestedVersion) && requestedVersion != "1" && requestedVersion != "1.0")
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(SharedProblemDetails.Create(400, "Unsupported API version",
                "https://anex.example/problems/unsupported-api-version", traceId,
                "Supported API versions are 1 and 1.0.", context.Request.Path, "unsupported_api_version"),
                ContractJson.DefaultOptions);
            return;
        }
        using (LogContext.PushProperty("traceId", traceId.ToString()))
        {
            await next(context);
        }
    }
}

public sealed class IdentityLogScopeMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var authenticated = context.User.Identity?.IsAuthenticated == true;
        using (LogContext.PushProperty("employeeId", !authenticated
            ? "anonymous"
            : context.User.FindFirst("workload_id") is null
                ? context.User.FindFirst("sub")?.Value ?? "unknown"
                : string.Empty))
        using (LogContext.PushProperty("orgNodeId", context.User.FindFirst("org_node_id")?.Value ?? string.Empty))
        {
            await next(context);
        }
    }
}

public sealed class SessionValidationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAuthenticationService authentication)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var requiresSession = context.User.Identity?.IsAuthenticated == true &&
            !string.IsNullOrEmpty(context.User.FindFirst("session_id")?.Value) &&
            !IsAnonymousAuthFlow(path) &&
            !path.StartsWith("/health", StringComparison.OrdinalIgnoreCase);
        if (requiresSession)
        {
            var result = await authentication.ValidateCurrentSessionAsync();
            if (result.IsFailure)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/problem+json";
                await context.Response.WriteAsJsonAsync(ProblemDetails.Create(401, "Session inactive",
                    "https://anex.example/problems/session-inactive", HttpTraceHeaders.ReadOrCreate(context),
                    "The device session is no longer active.", path, "session_inactive"),
                    ContractJson.DefaultOptions);
                return;
            }
        }

        await next(context);
    }

    private static bool IsAnonymousAuthFlow(string path) =>
        path.StartsWith("/api/v1/auth/authorize", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/auth/token", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/auth/development/login", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/auth/device/challenge", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/auth/device/token", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/v1/auth/workload/token", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/oauth/authorize", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/oauth/token", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/oauth/device", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/oauth/revoke", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/oauth/jwks", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/.well-known/", StringComparison.OrdinalIgnoreCase);
}

public sealed class GatewayMetrics
{
    public const string MeterName = "Anex.Gateway";
    private readonly Meter _meter;
    private readonly Counter<long> _requests;
    private readonly Counter<long> _errors;
    private readonly Histogram<double> _duration;
    private readonly Counter<long> _tokens;
    private readonly Counter<double> _cost;
    private readonly Counter<long> _quotaRejections;

    public GatewayMetrics()
    {
        _meter = new Meter(MeterName);
        _requests = _meter.CreateCounter<long>("anex.requests");
        _errors = _meter.CreateCounter<long>("anex.errors");
        _duration = _meter.CreateHistogram<double>("anex.request.duration_ms");
        _tokens = _meter.CreateCounter<long>("anex.tokens");
        _cost = _meter.CreateCounter<double>("anex.cost");
        _quotaRejections = _meter.CreateCounter<long>("anex.quota_rejections");
    }

    public void RecordRequest(string area, int status, double durationMs)
    {
        _requests.Add(1, new KeyValuePair<string, object?>("area", area), new KeyValuePair<string, object?>("status", status));
        if (status >= 400)
        {
            _errors.Add(1, new KeyValuePair<string, object?>("area", area));
        }

        _duration.Record(durationMs, new KeyValuePair<string, object?>("area", area));
    }

    public void RecordUsage(long inputTokens, long outputTokens, double cost) =>
        RecordTokensAndCost(inputTokens + outputTokens, cost);

    public void RecordQuotaRejection(string reason) =>
        _quotaRejections.Add(1, new KeyValuePair<string, object?>("reason", reason));

    public void RecordTokens(long tokens) => _tokens.Add(tokens);

    public void RecordCost(double cost) => _cost.Add(cost);

    private void RecordTokensAndCost(long tokens, double cost)
    {
        _tokens.Add(tokens);
        _cost.Add(cost);
    }
}

public sealed class RequestMetricsMiddleware(RequestDelegate next, GatewayMetrics metrics)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var timer = Stopwatch.StartNew();
        var area = (context.Request.Path.Value ?? string.Empty).Split('/').ElementAtOrDefault(1) ?? "root";
        try
        {
            await next(context);
        }
        finally
        {
            metrics.RecordRequest(area, context.Response.StatusCode, timer.Elapsed.TotalMilliseconds);
        }
    }
}
