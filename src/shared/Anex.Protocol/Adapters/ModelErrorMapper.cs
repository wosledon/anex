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
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;

namespace Anex.Protocol.Adapters;

public static class ModelErrorMapper
{
    public static ProblemDetails Map(
        ModelProtocol protocol,
        int httpStatus,
        string responseBody,
        TraceId traceId,
        string? instance = null)
    {
        var status = httpStatus is >= 400 and <= 599 ? httpStatus : 502;
        var native = ParseNativeError(protocol, responseBody);
        var title = GetTitle(status);
        var detail = string.IsNullOrWhiteSpace(native.Message)
            ? GetDefaultDetail(status)
            : Truncate(native.Message!, 1024);
        var code = native.Code ?? native.Type ?? GetDefaultCode(status);

        return ProblemDetails.Create(
            status,
            title,
            $"https://anex.example/problems/{GetSlug(status)}",
            traceId,
            detail,
            instance,
            code);
    }

    private static NativeError ParseNativeError(ModelProtocol protocol, string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return default;
        }

        try
        {
            using var document = JsonDocument.Parse(responseBody);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return default;
            }

            if (protocol == ModelProtocol.AnthropicMessages &&
                root.TryGetProperty("error", out var anthropicError) &&
                anthropicError.ValueKind == JsonValueKind.Object)
            {
                return new NativeError(
                    ReadString(anthropicError, "type"),
                    ReadString(anthropicError, "message"),
                    anthropicError.TryGetProperty("details", out var details) ? GetString(details) : null);
            }

            if (root.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String)
                {
                    return new NativeError(null, error.GetString(), null);
                }

                if (error.ValueKind == JsonValueKind.Object)
                {
                    return new NativeError(
                        ReadString(error, "type"),
                        ReadString(error, "message"),
                        error.TryGetProperty("code", out var code) ? GetString(code) : null);
                }
            }

            if (root.TryGetProperty("type", out var type) && root.TryGetProperty("message", out var message))
            {
                return new NativeError(GetString(type), GetString(message), null);
            }
        }
        catch (JsonException)
        {
            return default;
        }

        return default;
    }

    private static string? GetString(JsonElement element) =>
        element.ValueKind switch
        {
            JsonValueKind.String => element.GetString(),
            JsonValueKind.Number when element.TryGetInt64(out var value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture),
            _ => null
        };

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) ? GetString(property) : null;

    private static string? GetString(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string GetTitle(int status) => status switch
    {
        400 => "Invalid model request",
        401 => "Authentication failed",
        403 => "Model access denied",
        404 => "Model or endpoint not found",
        409 => "Model request conflict",
        413 => "Model request is too large",
        422 => "Model request validation failed",
        429 => "Model rate limit exceeded",
        500 => "Model provider failed",
        502 => "Model provider returned an invalid response",
        503 => "Model provider unavailable",
        504 => "Model request timed out",
        _ => "Model request failed"
    };

    private static string GetDefaultDetail(int status) => status switch
    {
        400 => "The request could not be accepted by the model provider.",
        401 => "The model provider rejected the supplied credentials.",
        403 => "The current identity is not allowed to invoke this model.",
        404 => "The requested model or compatibility endpoint was not found.",
        409 => "The request conflicts with the current model state.",
        413 => "The request exceeds the model provider payload limit.",
        422 => "The request failed model or capability validation.",
        429 => "The model provider rate limit or quota has been exceeded.",
        500 => "The model provider encountered an internal error.",
        502 => "The model provider returned a response that could not be parsed.",
        503 => "The model provider is temporarily unavailable.",
        504 => "The model provider did not complete the request before the timeout.",
        _ => "The model request could not be completed."
    };

    private static string GetDefaultCode(int status) => status switch
    {
        400 => "invalid_request",
        401 => "authentication_failed",
        403 => "access_denied",
        404 => "model_not_found",
        409 => "request_conflict",
        413 => "request_too_large",
        422 => "validation_failed",
        429 => "rate_limit_exceeded",
        500 => "provider_error",
        502 => "invalid_provider_response",
        503 => "provider_unavailable",
        504 => "request_timeout",
        _ => "model_request_failed"
    };

    private static string GetSlug(int status) => GetDefaultCode(status).Replace('_', '-');

    private static string Truncate(string value, int maximumLength) =>
        value.Length <= maximumLength ? value : value[..maximumLength];

    private readonly record struct NativeError(string? Type, string? Message, string? Code);
}
