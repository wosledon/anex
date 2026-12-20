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

using Anex.Core.Primitives;
using Microsoft.AspNetCore.Http;
using TraceIdPrimitive = Anex.Core.Primitives.TraceId;

namespace Anex.Protocol.Http;

public static class HttpTraceHeaders
{
    public const string TraceId = "X-Trace-Id";
    public const string TraceParent = "traceparent";
    public const string TraceState = "tracestate";
    public const string RequestId = "X-Request-Id";

    public static bool TryRead(HttpRequest? request, out TraceIdPrimitive traceId)
    {
        var value = request?.Headers[TraceId].ToString();
        return TraceIdPrimitive.TryParse(value, out traceId);
    }

    public static bool TryRead(HttpRequestMessage? request, out TraceIdPrimitive traceId)
    {
        if (request is not null && request.Headers.TryGetValues(TraceId, out var values))
        {
            return TraceIdPrimitive.TryParse(values.SingleOrDefault(), out traceId);
        }

        traceId = default;
        return false;
    }

    public static bool TryRead(HttpResponseMessage? response, out TraceIdPrimitive traceId)
    {
        if (response is not null && response.Headers.TryGetValues(TraceId, out var values))
        {
            return TraceIdPrimitive.TryParse(values.SingleOrDefault(), out traceId);
        }

        traceId = default;
        return false;
    }

    public static TraceIdPrimitive ReadOrCreate(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return TryRead(request, out var traceId) ? traceId : TraceIdPrimitive.New();
    }

    public static TraceIdPrimitive ReadOrCreate(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return TryRead(request, out var traceId) ? traceId : TraceIdPrimitive.New();
    }

    public static TraceIdPrimitive ReadOrCreate(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (TryRead(context.Request, out var traceId))
        {
            return traceId;
        }

        traceId = TraceIdPrimitive.New();
        context.TraceIdentifier = traceId.Value;
        return traceId;
    }

    public static void Write(HttpResponse? response, TraceIdPrimitive traceId)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers[TraceId] = traceId.ToString();
    }

    public static void Write(HttpResponseMessage? response, TraceIdPrimitive traceId)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Headers.Remove(TraceId);
        response.Headers.Add(TraceId, traceId.ToString());
    }

    public static void Write(HttpContext context, TraceIdPrimitive traceId)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.TraceIdentifier = traceId.Value;
        Write(context.Response, traceId);
    }
}

public static class ProtocolHttpHeaders
{
    public const string ContentType = "Content-Type";
    public const string Accept = "Accept";
    public const string Authorization = "Authorization";
    public const string IdempotencyKey = "Idempotency-Key";
    public const string UserAgent = "User-Agent";
    public const string AnthropicVersion = "anthropic-version";
    public const string AnthropicBeta = "anthropic-beta";
}
