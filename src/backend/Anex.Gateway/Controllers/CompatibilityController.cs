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
// Modified to release streaming resources even when enumerator cleanup fails (2026-12-25).
// Modified to account nested Responses and Anthropic streaming usage (2026-12-29).

using System.Diagnostics;
using System.Text.Json;
using Anex.Application.Catalog;
using Anex.Application.Gateway;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Gateway.Middleware;
using Anex.Infrastructure.External;
using Anex.Protocol.Adapters;
using Anex.Protocol.Http;
using Anex.Protocol.Streaming;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ApplicationException = Anex.Application.Common.ApplicationException;
using ModelProtocol = Anex.Domain.ModelProtocol;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Controllers;

[Authorize]
[EnableRateLimiting("model")]
public sealed class CompatibilityController(IModelInvocationService invocations, ICatalogService catalog,
    IConfiguration configuration) : ApiControllerBase
{
    [HttpGet("v1/models")]
    public async Task<ActionResult> ModelsAsync()
    {
        var result = await catalog.GetEmployeeModelsAsync(null, null);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        return NativeJson(new OpenAiModelListResponse("list", result.Value.Items.Select(model => new OpenAiModelDescriptor(
            model.LogicalName, "model", DateTimeOffset.UtcNow.ToUnixTimeSeconds(), "anex")).ToArray()), false);
    }

    [HttpPost("v1/chat/completions")]
    public Task<ActionResult> ChatAsync() => InvokeNativeAsync("chat/completions", ModelProtocol.OpenAiCompletions);

    [HttpPost("v1/responses")]
    public Task<ActionResult> ResponsesAsync() => InvokeNativeAsync("responses", ModelProtocol.OpenAiResponses);

    [HttpPost("v1/messages")]
    public Task<ActionResult> MessagesAsync() => InvokeNativeAsync("messages", ModelProtocol.AnthropicMessages);

    [HttpPost("v1/embeddings")]
    public Task<ActionResult> EmbeddingsAsync() => InvokeNativeAsync("embeddings", ModelProtocol.Embeddings);

    [HttpPost("v1/rerank")]
    public Task<ActionResult> RerankAsync() => InvokeNativeAsync("rerank", ModelProtocol.Rerank);

    private async Task<ActionResult> InvokeNativeAsync(string endpoint, ModelProtocol protocol)
    {
        JsonElement body;
        try
        {
            using var document = await JsonDocument.ParseAsync(Request.Body, cancellationToken: HttpContext.RequestAborted);
            body = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return NativeError(protocol, 400, "invalid_json", "The request body is not valid JSON.");
        }

        var stream = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("stream", out var streamValue) &&
                     (streamValue.ValueKind == JsonValueKind.True || (streamValue.ValueKind == JsonValueKind.String && streamValue.GetString() == "true"));
        var headers = new Dictionary<string, string>
        {
            ["anthropic-version"] = Request.Headers["anthropic-version"].ToString(),
            ["anthropic-beta"] = Request.Headers["anthropic-beta"].ToString(),
            ["idempotency-key"] = Request.Headers["Idempotency-Key"].ToString(),
            ["accept"] = Request.Headers["accept"].ToString(),
            ["user-agent"] = Request.Headers["user-agent"].ToString()
        };
        var result = await invocations.InvokeAsync(new ModelInvocationRequest("/" + endpoint, protocol, body, stream,
            HttpTraceHeaders.ReadOrCreate(HttpContext).ToString(), Request.Headers["Idempotency-Key"], headers,
            null, null, null, null), HttpContext.RequestAborted);
        if (result.IsFailure)
        {
            return NativeError(protocol, StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        var outcome = result.Value;
        if (outcome.ErrorCode is not null)
        {
            return NativeError(protocol, outcome.StatusCode, outcome.ErrorCode, outcome.ErrorMessage ?? "The model request failed.");
        }

        if (!stream)
        {
            Response.StatusCode = outcome.StatusCode;
            Response.ContentType = outcome.ContentType;
            await Response.Body.WriteAsync(outcome.Body ?? [], HttpContext.RequestAborted);
            return new EmptyResult();
        }

        if (outcome.Response is null)
        {
            return NativeError(protocol, 502, "invalid_stream", "The upstream did not return a stream.");
        }

        await WriteStreamAsync(outcome, HttpContext.RequestAborted);
        return new EmptyResult();
    }

    private async Task WriteStreamAsync(ModelInvocationOutcome outcome, CancellationToken cancellationToken)
    {
        var timer = Stopwatch.StartNew();
        var usage = new StreamingUsage();
        var completed = false;
        var cancelled = false;
        var timedOut = false;
        Response.StatusCode = outcome.StatusCode;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers["X-Accel-Buffering"] = "no";
        using var totalTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        totalTimeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Models:DefaultTimeoutSeconds", 120), 1, 3600)));
        using var firstTokenTimeout = CancellationTokenSource.CreateLinkedTokenSource(totalTimeout.Token);
        firstTokenTimeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Models:FirstTokenTimeoutSeconds", 30), 1, 300)));
        var enumerator = SseStreamReader.ReadAsync(outcome.Response!.Content, totalTimeout.Token).GetAsyncEnumerator(totalTimeout.Token);
        try
        {
            while (true)
            {
                bool moved;
                try
                {
                    moved = await enumerator.MoveNextAsync().AsTask().WaitAsync(firstTokenTimeout.Token);
                }
                catch (OperationCanceledException) when (totalTimeout.IsCancellationRequested)
                {
                    timedOut = true;
                    await WriteNativeStreamErrorAsync(outcome.Protocol, 504, "request_timeout", "The model request exceeded its total timeout.");
                    break;
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    await WriteNativeStreamErrorAsync(outcome.Protocol, 504, "first_token_timeout", "The upstream did not produce a token in time.");
                    break;
                }

                if (!moved)
                {
                    completed = true;
                    break;
                }

                if (usage.FirstTokenLatencyMs == 0)
                {
                    usage = usage with { FirstTokenLatencyMs = timer.ElapsedMilliseconds };
                    firstTokenTimeout.CancelAfter(Timeout.InfiniteTimeSpan);
                }

                var sseEvent = enumerator.Current;
                usage = NativeStreamUsage.Merge(usage, sseEvent.Data, outcome.Protocol);
                await WriteSseEventAsync(sseEvent, totalTimeout.Token);
            }
        }
        catch (OperationCanceledException) when (totalTimeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            timedOut = true;
            await WriteNativeStreamErrorAsync(outcome.Protocol, 504, "request_timeout", "The model request exceeded its total timeout.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancelled = true;
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException)
        {
            await WriteNativeStreamErrorAsync(outcome.Protocol, 502, "stream_interrupted", "The upstream stream was interrupted.");
        }
        finally
        {
            try
            {
                try
                {
                    await enumerator.DisposeAsync();
                }
                catch (Exception exception) when ((timedOut || cancelled) &&
                    exception is OperationCanceledException or IOException or HttpRequestException or NotSupportedException)
                {
                    // Stream cleanup must not mask the timeout or cancellation already sent to the client.
                }
            }
            finally
            {
                if (outcome.CompleteAsync is not null)
                {
                    await invocations.CompleteStreamingAsync(outcome, usage, completed, cancelled, timedOut, CancellationToken.None);
                }
                else
                {
                    outcome.Response?.Dispose();
                }
            }
        }
    }

    private async Task WriteSseEventAsync(SseEvent sseEvent, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(sseEvent.Event))
        {
            await Response.WriteAsync("event: " + sseEvent.Event + "\n", cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(sseEvent.Id))
        {
            await Response.WriteAsync("id: " + sseEvent.Id + "\n", cancellationToken);
        }

        if (sseEvent.Retry is not null)
        {
            await Response.WriteAsync("retry: " + sseEvent.Retry + "\n", cancellationToken);
        }

        foreach (var line in sseEvent.Data.Split('\n'))
        {
            await Response.WriteAsync("data: " + line + "\n", cancellationToken);
        }

        await Response.WriteAsync("\n", cancellationToken);
        await Response.Body.FlushAsync(cancellationToken);
    }

    private async Task WriteNativeStreamErrorAsync(ModelProtocol protocol, int status, string code, string message)
    {
        if (protocol == ModelProtocol.AnthropicMessages)
        {
            await Response.WriteAsync("event: error\ndata: " + JsonSerializer.Serialize(new AnthropicErrorEnvelope("error",
                new AnthropicErrorDetail(code, message)), Anex.Protocol.Json.AnexJsonOptions.Anthropic) + "\n\n", HttpContext.RequestAborted);
        }
        else
        {
            await Response.WriteAsync("data: " + JsonSerializer.Serialize(new OpenAiErrorEnvelope(new OpenAiErrorDetail(code, message)),
                Anex.Protocol.Json.AnexJsonOptions.OpenAi) + "\n\n", HttpContext.RequestAborted);
        }

        await Response.Body.FlushAsync(HttpContext.RequestAborted);
    }

    private ActionResult NativeError(ModelProtocol protocol, int status, string code, string message)
    {
        Response.StatusCode = status;
        Response.ContentType = "application/json";
        var traceId = HttpTraceHeaders.ReadOrCreate(HttpContext);
        HttpTraceHeaders.Write(HttpContext, traceId);
        var problem = SharedProblemDetails.Create(status, "Model request failed", "https://anex.example/problems/model-request-failed",
            traceId, message, Request.Path, code);
        var native = ErrorHandling.ToNativeError(DtoMappingBridge.ToContract(protocol), problem);
        return NativeJson(native, protocol == ModelProtocol.AnthropicMessages);
    }

    private ActionResult NativeJson(object payload, bool anthropic) =>
        Content(JsonSerializer.Serialize(payload, anthropic
            ? Anex.Protocol.Json.AnexJsonOptions.Anthropic
            : Anex.Protocol.Json.AnexJsonOptions.OpenAi), "application/json");

    private static int StatusFor(ResultError error) => error.Code == "request_timeout" ? 504 : error.Kind switch
    {
        ResultErrorKind.Validation => 400,
        ResultErrorKind.Unauthorized => 401,
        ResultErrorKind.Forbidden => 403,
        ResultErrorKind.NotFound => 404,
        ResultErrorKind.Conflict => 409,
        ResultErrorKind.Unavailable => 503,
        _ => 500
    };
}

public static class NativeStreamUsage
{
    public static StreamingUsage Merge(StreamingUsage current, string data, ModelProtocol protocol)
    {
        try
        {
            using var document = JsonDocument.Parse(data);
            var root = document.RootElement;
            var input = ReadLong(root, "input_tokens", "prompt_tokens");
            var output = ReadLong(root, "output_tokens", "completion_tokens");
            var cached = ReadLong(root, "cache_read_input_tokens");
            var reasoning = ReadLong(root, "reasoning_tokens");
            if (root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
            {
                input = Math.Max(input, ReadLong(message, "input_tokens"));
                cached = Math.Max(cached, ReadLong(message, "cache_read_input_tokens"));
                if (message.TryGetProperty("usage", out var messageUsage) && messageUsage.ValueKind == JsonValueKind.Object)
                {
                    MergeUsage(messageUsage, protocol, ref input, ref output, ref cached, ref reasoning);
                }
            }

            if (root.TryGetProperty("response", out var response) && response.ValueKind == JsonValueKind.Object &&
                response.TryGetProperty("usage", out var responseUsage) && responseUsage.ValueKind == JsonValueKind.Object)
            {
                MergeUsage(responseUsage, protocol, ref input, ref output, ref cached, ref reasoning);
            }

            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                MergeUsage(usage, protocol, ref input, ref output, ref cached, ref reasoning);
            }

            return current with
            {
                InputTokens = Math.Max(current.InputTokens, input),
                OutputTokens = Math.Max(current.OutputTokens, output),
                CachedInputTokens = Math.Max(current.CachedInputTokens, cached),
                ReasoningTokens = Math.Max(current.ReasoningTokens, reasoning)
            };
        }
        catch (JsonException)
        {
            return current;
        }
    }

    private static void MergeUsage(JsonElement usage, ModelProtocol protocol, ref long input, ref long output,
        ref long cached, ref long reasoning)
    {
        input = Math.Max(input, ReadLong(usage, "input_tokens", "prompt_tokens"));
        output = Math.Max(output, ReadLong(usage, "output_tokens", "completion_tokens"));
        if (input == 0 && output == 0 && protocol is ModelProtocol.Embeddings or ModelProtocol.Rerank)
        {
            input = ReadLong(usage, "total_tokens");
        }

        cached = Math.Max(cached, ReadLong(usage, "cache_read_input_tokens"));
        reasoning = Math.Max(reasoning, ReadLong(usage, "reasoning_tokens"));
        if (usage.TryGetProperty("prompt_tokens_details", out var prompt) && prompt.ValueKind == JsonValueKind.Object)
        {
            cached = Math.Max(cached, ReadLong(prompt, "cached_tokens"));
            reasoning = Math.Max(reasoning, ReadLong(prompt, "reasoning_tokens"));
        }

        if (usage.TryGetProperty("input_tokens_details", out var inputDetails) && inputDetails.ValueKind == JsonValueKind.Object)
        {
            cached = Math.Max(cached, ReadLong(inputDetails, "cached_tokens"));
            reasoning = Math.Max(reasoning, ReadLong(inputDetails, "reasoning_tokens"));
        }

        if (usage.TryGetProperty("output_tokens_details", out var outputDetails) && outputDetails.ValueKind == JsonValueKind.Object)
        {
            reasoning = Math.Max(reasoning, ReadLong(outputDetails, "reasoning_tokens"));
        }
    }

    private static long ReadLong(JsonElement element, params string[] names)
    {
        foreach (var name in names)
        {
            if (element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number))
            {
                return number;
            }
        }

        return 0;
    }
}
