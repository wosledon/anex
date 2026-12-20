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

using System.Text.Json;
using Anex.Application.Common;
using Anex.Contracts.Common;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Protocol.Adapters;
using Anex.Protocol.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;
using ApplicationException = Anex.Application.Common.ApplicationException;
using Problem = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Middleware;

public static class ErrorHandling
{
    public static async Task WriteAsync(HttpContext context, Exception exception, ILogger logger)
    {
        var traceId = HttpTraceHeaders.ReadOrCreate(context);
        HttpTraceHeaders.Write(context, traceId);
        var native = context.Request.Path.Value?.StartsWith("/v1/", StringComparison.OrdinalIgnoreCase) == true;
        var status = exception switch
        {
            UnauthorizedAccessException => 403,
            ApplicationException application => application.StatusCode,
            KeyNotFoundException => 404,
            ArgumentException => 400,
            OperationCanceledException => 499,
            InvalidOperationException => 409,
            _ => 500
        };
        var code = exception is ApplicationException appException ? appException.Code : status switch
        {
            400 => "invalid_request",
            403 => "access_denied",
            404 => "not_found",
            409 => "conflict",
            _ => "internal_error"
        };
        var title = status switch
        {
            400 => "Invalid request",
            401 => "Authentication required",
            403 => "Access denied",
            404 => "Resource not found",
            409 => "Conflict",
            _ => "Request failed"
        };
        var detail = status == 500 ? "An unexpected error occurred." : exception.Message;
        if (status >= 500)
        {
            logger.LogError(exception, "Unhandled request failure trace {TraceId}", traceId);
        }

        if (native)
        {
            var protocol = context.Request.Path.Value!.Contains("messages", StringComparison.OrdinalIgnoreCase)
                ? Anex.Contracts.Catalog.ModelProtocol.AnthropicMessages
                : Anex.Contracts.Catalog.ModelProtocol.OpenAiChatCompletions;
            var problem = ModelErrorMapper.Map(protocol, status, JsonSerializer.Serialize(new { error = new { type = code, message = detail } }),
                traceId, context.Request.Path);
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(ToNativeError(protocol, problem), Anex.Protocol.Json.AnexJsonOptions.ForProtocol(protocol));
            return;
        }

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(Problem.Create(status, title,
            $"https://anex.example/problems/{code.Replace('_', '-')}", traceId, detail,
            context.Request.Path, code), ContractJson.DefaultOptions);
    }

    public static object ToNativeError(Anex.Contracts.Catalog.ModelProtocol protocol, Problem problem) =>
        protocol == Anex.Contracts.Catalog.ModelProtocol.AnthropicMessages
            ? new AnthropicErrorEnvelope("error", new AnthropicErrorDetail(problem.Code ?? "api_error", problem.Detail ?? problem.Title))
            : new OpenAiErrorEnvelope(new OpenAiErrorDetail(problem.Code ?? "api_error", problem.Detail ?? problem.Title));
}

public sealed class DeniedResultAuditFilter(IAuditWriter auditWriter, ITraceContextAccessor traceContext,
    IPermissionContextAccessor permissions) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { StatusCode: StatusCodes.Status403Forbidden } &&
            context.HttpContext.Request.Path.Value?.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) == true)
        {
            await auditWriter.WriteAsync("api.access.denied", "Api", context.HttpContext.Request.Path,
                "Denied", traceContext.TraceId, category: "Security",
                organizationId: permissions.Current.OrganizationId);
        }

        await next();
    }
}
