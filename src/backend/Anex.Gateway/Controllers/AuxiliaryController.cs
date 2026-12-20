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

using System.Security.Cryptography;
using System.Text.Json;
using Anex.Application.Gateway;
using Anex.Contracts.Common;
using Anex.Contracts.Protocols;
using Anex.Core.Primitives;
using Anex.Gateway.Middleware;
using Anex.Protocol.Adapters;
using Anex.Protocol.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SharedProblemDetails = Anex.Contracts.Common.ProblemDetails;

namespace Anex.Gateway.Controllers;

[Authorize]
[EnableRateLimiting("model")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status400BadRequest, "application/json")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status401Unauthorized, "application/json")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status403Forbidden, "application/json")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status404NotFound, "application/json")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status409Conflict, "application/json")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status429TooManyRequests, "application/json")]
[ProducesResponseType(typeof(OpenAiErrorEnvelope), StatusCodes.Status500InternalServerError, "application/json")]
public sealed class AuxiliaryController(IAuxiliaryGatewayService gateway) : ApiControllerBase
{
    [HttpPost("v1/files")]
    [HttpPost("api/v1/me/files")]
    [RequestSizeLimit(536870912)]
    public async Task<ActionResult> UploadFileAsync([FromForm] IFormFile file, [FromForm] string purpose,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return NativeError(400, "invalid_file", "A non-empty file is required.");
        }

        await using var content = file.OpenReadStream();
        string hash;
        using (var sha = SHA256.Create())
        {
            hash = Convert.ToHexString(await sha.ComputeHashAsync(content, cancellationToken)).ToLowerInvariant();
            content.Position = 0;
        }

        var result = await gateway.UploadFileAsync(new FileUploadMetadataRequest(purpose, file.FileName,
            file.ContentType ?? "application/octet-stream", file.Length, hash), content, cancellationToken);
        if (Request.Path.StartsWithSegments("/api"))
        {
            return Handle(result);
        }

        return result.IsFailure ? NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message) :
            NativeJson(ToOpenAiFile(result.Value));
    }

    [HttpGet("v1/files")]
    public async Task<ActionResult> ListNativeFilesAsync([FromQuery] string? purpose, [FromQuery] string? status,
        [FromQuery] int? limit, [FromQuery] string? after, [FromQuery] string? before, [FromQuery] string? order)
    {
        var result = await gateway.ListFilesAsync(new FileQueryRequest(purpose, ParseFileStatus(status), limit,
            after, before, order));
        return result.IsFailure ? NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message) :
            NativeJson(new OpenAiFileListResponse("list", result.Value.Data.Select(ToOpenAiFile).ToArray(),
                result.Value.FirstId, result.Value.LastId, result.Value.HasMore));
    }

    [HttpGet("v1/files/{id}")]
    public async Task<ActionResult> GetNativeFileAsync(string id)
    {
        var result = await gateway.GetFileAsync(id);
        return result.IsFailure ? NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message) :
            NativeJson(ToOpenAiFile(result.Value));
    }

    [HttpGet("v1/files/{id}/content")]
    public async Task<ActionResult> DownloadNativeFileAsync(string id, CancellationToken cancellationToken)
    {
        var result = await gateway.DownloadFileAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpDelete("v1/files/{id}")]
    public async Task<ActionResult> DeleteNativeFileAsync(string id)
    {
        var result = await gateway.DeleteFileAsync(id);
        return result.IsFailure ? NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message) :
            NativeJson(new OpenAiFileDeleteResponse(result.Value.Id, "file", result.Value.Deleted));
    }

    [HttpGet("api/v1/me/files")]
    public Task<ActionResult> ListFilesAsync([FromQuery] string? purpose, [FromQuery] string? status,
        [FromQuery] int? limit, [FromQuery] string? after, [FromQuery] string? before, [FromQuery] string? order) =>
        Handle(gateway.ListFilesAsync(new FileQueryRequest(purpose, ParseFileStatus(status), limit, after, before, order)));

    [HttpGet("api/v1/me/files/{id}")]
    public Task<ActionResult> GetFileAsync(string id) => Handle(gateway.GetFileAsync(id));

    [HttpGet("api/v1/me/files/{id}/content")]
    public async Task<ActionResult> DownloadFileAsync(string id, CancellationToken cancellationToken)
    {
        var result = await gateway.DownloadFileAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpDelete("api/v1/me/files/{id}")]
    public Task<ActionResult> DeleteFileAsync(string id) => Handle(gateway.DeleteFileAsync(id));

    [HttpPost("v1/batches")]
    public async Task<ActionResult> SubmitNativeBatchAsync(OpenAiBatchCreateRequest request)
    {
        var result = await gateway.SubmitBatchAsync(new BatchSubmitRequest(request.InputFileId, request.Endpoint,
            request.CompletionWindow, request.Metadata));
        if (result.IsFailure)
        {
            return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        var descriptor = await gateway.GetBatchDescriptorAsync(result.Value.BatchId);
        return descriptor.IsFailure
            ? NativeError(StatusFor(descriptor.Error!), descriptor.Error!.Code, descriptor.Error.Message)
            : NativeJson(ToOpenAiBatch(descriptor.Value));
    }

    [HttpGet("v1/batches")]
    public async Task<ActionResult> ListNativeBatchesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 100)
    {
        var result = await gateway.ListBatchDescriptorsAsync(page, pageSize);
        if (result.IsFailure)
        {
            return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        var items = result.Value.Items.Select(ToOpenAiBatch).ToArray();
        return NativeJson(new OpenAiBatchListResponse("list", items, items.FirstOrDefault()?.Id,
            items.LastOrDefault()?.Id, result.Value.Page < (result.Value.TotalCount + result.Value.PageSize - 1) / result.Value.PageSize));
    }

    [HttpGet("v1/batches/{id}")]
    public async Task<ActionResult> GetNativeBatchAsync(string id)
    {
        var result = await gateway.GetBatchDescriptorAsync(id);
        return result.IsFailure ? NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message) :
            NativeJson(ToOpenAiBatch(result.Value));
    }

    [HttpPost("v1/batches/{id}/cancel")]
    public async Task<ActionResult> CancelNativeBatchAsync(string id)
    {
        var result = await gateway.CancelBatchAsync(id);
        if (result.IsFailure)
        {
            return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        var descriptor = await gateway.GetBatchDescriptorAsync(id);
        return descriptor.IsFailure
            ? NativeError(StatusFor(descriptor.Error!), descriptor.Error!.Code, descriptor.Error.Message)
            : NativeJson(ToOpenAiBatch(descriptor.Value));
    }

    [HttpPost("v1/batches/{id}/retry")]
    public async Task<ActionResult> RetryNativeBatchAsync(string id)
    {
        var result = await gateway.RetryBatchAsync(new BatchRetryRequest(id));
        if (result.IsFailure)
        {
            return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        var descriptor = await gateway.GetBatchDescriptorAsync(result.Value.RetryBatchId);
        return descriptor.IsFailure
            ? NativeError(StatusFor(descriptor.Error!), descriptor.Error!.Code, descriptor.Error.Message)
            : NativeJson(ToOpenAiBatch(descriptor.Value));
    }

    [HttpGet("v1/batches/{id}/results")]
    public async Task<ActionResult> DownloadNativeBatchResultsAsync(string id, CancellationToken cancellationToken)
    {
        var result = await gateway.DownloadBatchResultsAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
        }

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpPost("api/v1/me/batches")]
    public Task<ActionResult> SubmitBatchAsync(BatchSubmitRequest request) => Handle(gateway.SubmitBatchAsync(request), 201);

    [HttpGet("api/v1/me/batches")]
    public Task<ActionResult> ListBatchesAsync([FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        Handle(gateway.ListBatchesAsync(page, pageSize));

    [HttpGet("api/v1/me/batches/{id}")]
    public Task<ActionResult> GetBatchAsync(string id) => Handle(gateway.GetBatchAsync(id));

    [HttpGet("api/v1/me/batches/{id}/results")]
    public Task<ActionResult> GetBatchResultsAsync(string id) => Handle(gateway.GetBatchResultsAsync(id));

    [HttpGet("api/v1/me/batches/{id}/results/content")]
    public async Task<ActionResult> DownloadBatchResultsAsync(string id, CancellationToken cancellationToken)
    {
        var result = await gateway.DownloadBatchResultsAsync(id, cancellationToken);
        if (result.IsFailure)
        {
            return Handle(result);
        }

        return File(result.Value.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpPost("api/v1/me/batches/retry")]
    public Task<ActionResult> RetryBatchAsync(BatchRetryRequest request) => Handle(gateway.RetryBatchAsync(request), 202);

    [HttpPost("api/v1/me/batches/{id}/cancel")]
    public Task<ActionResult> CancelBatchAsync(string id) => Handle(gateway.CancelBatchAsync(id));

    [HttpPost("api/v1/me/token/count")]
    public Task<ActionResult> CountTokensAsync(TokenCountRequest request) => Handle(gateway.CountTokensAsync(request));

    [HttpPost("v1/token/count")]
    public async Task<ActionResult> CountNativeTokensAsync([FromBody] JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object)
        {
            return NativeError(400, "invalid_request", "The token-count request must be a JSON object.");
        }

        var anthropic = body.TryGetProperty("max_tokens", out _);
        try
        {
            var model = body.TryGetProperty("model", out var modelValue) ? modelValue.GetString() ?? string.Empty : string.Empty;
            var messages = body.TryGetProperty("messages", out var messagesValue) && messagesValue.ValueKind == JsonValueKind.Array
                ? messagesValue.EnumerateArray().Select(message => new OpenAiChatMessage(
                    message.TryGetProperty("role", out var role) ? role.GetString() ?? "user" : "user",
                    message.TryGetProperty("content", out var content) ? content : null)).ToArray()
                : [];
            JsonElement? system = body.TryGetProperty("system", out var systemValue) ? systemValue : null;
            IReadOnlyList<OpenAiToolDefinition>? tools = null;
            if (body.TryGetProperty("tools", out var toolsValue) && toolsValue.ValueKind == JsonValueKind.Array)
            {
                tools = toolsValue.EnumerateArray().Select(tool =>
                {
                    if (tool.TryGetProperty("function", out var function))
                    {
                        return (JsonSerializer.Deserialize<OpenAiToolDefinition>(function.GetRawText(),
                            Anex.Protocol.Json.AnexJsonOptions.OpenAi) ?? throw new JsonException("Invalid tool definition.")) with
                        { Type = "function" };
                    }

                    var name = tool.TryGetProperty("name", out var nameValue) ? nameValue.GetString() ?? string.Empty : string.Empty;
                    return new OpenAiToolDefinition("function", new OpenAiFunctionDefinition(name));
                }).ToArray();
            }

            int? maxTokens = null;
            if (body.TryGetProperty("max_tokens", out var maxValue) && maxValue.TryGetInt32(out var maximum))
            {
                maxTokens = maximum;
            }
            else if (body.TryGetProperty("max_completion_tokens", out var completionValue) && completionValue.TryGetInt32(out var completion))
            {
                maxTokens = completion;
            }
            var result = await gateway.CountTokensAsync(new TokenCountRequest(model, messages, tools, system, maxTokens));
            if (result.IsFailure)
            {
                return NativeError(StatusFor(result.Error!), result.Error!.Code, result.Error.Message);
            }

            return anthropic
                ? NativeJson(new AnthropicTokenCountResponse(result.Value.InputTokens, result.Value.Model, true,
                    result.Value.TokenizerVersion, result.Value.Truncated, result.Value.Message))
                : NativeJson(new OpenAiTokenCountResponse(result.Value.InputTokens, result.Value.TotalTokens, true,
                    result.Value.Model, result.Value.TokenizerVersion, result.Value.Truncated, result.Value.Message));
        }
        catch (JsonException)
        {
            return NativeError(400, "invalid_request", "The token-count request is not valid JSON.");
        }
        catch (InvalidOperationException)
        {
            return NativeError(400, "invalid_request", "The token-count request has an invalid shape.");
        }
    }

    private static OpenAiFileObject ToOpenAiFile(FileMetadataResponse file) => new(file.Id, "file", file.ContentLength,
        file.CreatedAt.ToUnixTimeSeconds(), file.FileName, file.Purpose, file.Status.ToString().ToLowerInvariant(),
        file.ExpiresAt?.ToUnixTimeSeconds(), file.StatusDetails);

    private static OpenAiBatchObject ToOpenAiBatch(BatchDescriptor batch) => new(batch.Status.BatchId, "batch",
        batch.Endpoint, batch.Status.InputFileId, batch.CompletionWindow, batch.Status.Status.ToString().ToLowerInvariant(),
        batch.Status.CreatedAt.ToUnixTimeSeconds(), batch.Status.RequestCounts, batch.Status.OutputFileId, batch.Status.ErrorFileId,
        batch.Status.CompletedAt?.ToUnixTimeSeconds(), batch.Status.CancelledAt?.ToUnixTimeSeconds(), batch.Status.FailedAt?.ToUnixTimeSeconds(),
        batch.Status.ExpiresAt?.ToUnixTimeSeconds(), batch.Status.Metadata);

    private static FileStatus? ParseFileStatus(string? status) =>
        Enum.TryParse<FileStatus>(status, true, out var parsed) ? parsed : null;

    private ActionResult NativeJson(object payload) => Content(JsonSerializer.Serialize(payload,
        Anex.Protocol.Json.AnexJsonOptions.OpenAi), "application/json");

    private ActionResult NativeError(int status, string code, string message)
    {
        Response.StatusCode = status;
        Response.ContentType = "application/json";
        var traceId = HttpTraceHeaders.ReadOrCreate(HttpContext);
        HttpTraceHeaders.Write(HttpContext, traceId);
        var problem = SharedProblemDetails.Create(status, "Auxiliary request failed",
            "https://anex.example/problems/auxiliary-request-failed", traceId, message, Request.Path, code);
        var native = ErrorHandling.ToNativeError(Anex.Contracts.Catalog.ModelProtocol.OpenAiChatCompletions, problem);
        return NativeJson(native);
    }

    private static int StatusFor(ResultError error) => error.Kind switch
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
