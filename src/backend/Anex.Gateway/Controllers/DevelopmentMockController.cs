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

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Contracts.Protocols;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Anex.Gateway.Controllers;

[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("mock/v1")]
public sealed class DevelopmentMockController(IConfiguration configuration) : ControllerBase
{
    private bool Enabled => configuration.GetValue("Auth:DevelopmentIdentitiesEnabled", false);
    private static readonly ConcurrentDictionary<string, MockFile> Files = new();
    private static readonly ConcurrentDictionary<string, MockBatch> Batches = new();

    [HttpGet("models")]
    public IActionResult Models() => Enabled
        ? NativeJson(new OpenAiModelListResponse("list", [new OpenAiModelDescriptor("mock-chat", "model", 1, "anex-mock")]), false)
        : NotFound();

    [HttpPost("chat/completions")]
    public async Task<ActionResult> ChatAsync()
    {
        if (!Enabled) return NotFound();
        using var document = await JsonDocument.ParseAsync(Request.Body);
        var model = document.RootElement.GetProperty("model").GetString()!;
        var stream = document.RootElement.TryGetProperty("stream", out var value) && value.GetBoolean();
        if (!stream)
        {
            return NativeJson(new OpenAiChatCompletionResponse("chatcmpl-mock", "chat.completion", DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                model, [new OpenAiChatChoice(0, new OpenAiChatMessage("assistant", JsonSerializer.SerializeToElement("Mock response.")), "stop")],
                new OpenAiUsage(12, 4, 16)), false);
        }

        Response.ContentType = "text/event-stream";
        var id = "chatcmpl-mock";
        var created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var chunk in new[]
        {
            new OpenAiChatCompletionChunk(id, "chat.completion.chunk", created, model,
                [new OpenAiChatChunkChoice(0, new OpenAiChatDelta("assistant", JsonSerializer.SerializeToElement("Mock ")))]),
            new OpenAiChatCompletionChunk(id, "chat.completion.chunk", created, model,
                [new OpenAiChatChunkChoice(0, new OpenAiChatDelta(null, JsonSerializer.SerializeToElement("response.")))]),
            new OpenAiChatCompletionChunk(id, "chat.completion.chunk", created, model,
                [new OpenAiChatChunkChoice(0, new OpenAiChatDelta(), "stop")]),
            new OpenAiChatCompletionChunk(id, "chat.completion.chunk", created, model, [], new OpenAiUsage(12, 4, 16))
        })
        {
            await Response.WriteAsync("data: " + JsonSerializer.Serialize(chunk, Anex.Protocol.Json.AnexJsonOptions.OpenAi) + "\n\n");
        }

        await Response.WriteAsync("data: [DONE]\n\n");
        return new EmptyResult();
    }

    [HttpPost("responses")]
    public async Task<ActionResult> ResponsesAsync()
    {
        if (!Enabled) return NotFound();
        using var document = await JsonDocument.ParseAsync(Request.Body);
        var model = document.RootElement.GetProperty("model").GetString()!;
        var response = new OpenAiResponsesResponse("resp-mock", "response", DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            "completed", model, [new OpenAiResponsesOutputItem("msg-mock", "message", "completed", "assistant",
                [new OpenAiResponsesOutputContent("output_text", "Mock response.")])], new OpenAiUsage(12, 4, 16));
        var stream = document.RootElement.TryGetProperty("stream", out var value) && value.GetBoolean();
        if (!stream) return NativeJson(response, false);
        Response.ContentType = "text/event-stream";
        await WriteEventAsync("response.created", new { type = "response.created", response });
        await WriteEventAsync("response.output_text.delta", new
        {
            type = "response.output_text.delta",
            item_id = "msg-mock",
            output_index = 0,
            content_index = 0,
            delta = "Mock response."
        });
        await WriteEventAsync("response.completed", new { type = "response.completed", response });
        return new EmptyResult();
    }

    [HttpPost("messages")]
    public async Task<ActionResult> MessagesAsync()
    {
        if (!Enabled) return NotFound();
        using var document = await JsonDocument.ParseAsync(Request.Body);
        var model = document.RootElement.GetProperty("model").GetString()!;
        var response = new AnthropicMessagesResponse("msg-mock", "message", "assistant",
            [new AnthropicContentBlock("text", Text: "Mock response.")], model, "end_turn", null, new AnthropicUsage(12, 4));
        var stream = document.RootElement.TryGetProperty("stream", out var value) && value.GetBoolean();
        if (!stream) return NativeJson(response, true);
        Response.ContentType = "text/event-stream";
        await WriteAnthropicEventAsync("message_start", new { type = "message_start", message = response });
        await WriteAnthropicEventAsync("content_block_start", new
        {
            type = "content_block_start",
            index = 0,
            content_block = new { type = "text", text = string.Empty }
        });
        await WriteAnthropicEventAsync("content_block_delta", new
        {
            type = "content_block_delta",
            index = 0,
            delta = new { type = "text_delta", text = "Mock response." }
        });
        await WriteAnthropicEventAsync("content_block_stop", new { type = "content_block_stop", index = 0 });
        await WriteAnthropicEventAsync("message_delta", new
        {
            type = "message_delta",
            delta = new { stop_reason = "end_turn" },
            usage = new { output_tokens = 4 }
        });
        await WriteAnthropicEventAsync("message_stop", new { type = "message_stop" });
        return new EmptyResult();
    }

    [HttpPost("embeddings")]
    public async Task<ActionResult> EmbeddingsAsync()
    {
        if (!Enabled) return NotFound();
        using var document = await JsonDocument.ParseAsync(Request.Body);
        var model = document.RootElement.GetProperty("model").GetString()!;
        return NativeJson(new OpenAiEmbeddingsResponse("list", [new OpenAiEmbedding("embedding", 0, [0.1f, 0.2f, 0.3f])],
            model, new OpenAiEmbeddingUsage(12, 12)), false);
    }

    [HttpPost("rerank")]
    public async Task<ActionResult> RerankAsync()
    {
        if (!Enabled) return NotFound();
        using var document = await JsonDocument.ParseAsync(Request.Body);
        var model = document.RootElement.GetProperty("model").GetString()!;
        return NativeJson(new RerankResponse("list", [new RerankResult(0, 0.9m), new RerankResult(1, 0.4m)], model,
            new RerankUsage(12, 12), "rerank-mock"), false);
    }

    [HttpPost("files")]
    [RequestSizeLimit(536870912)]
    public async Task<IActionResult> UploadFileAsync([FromForm] IFormFile file, [FromForm] string purpose)
    {
        if (!Enabled) return NotFound();
        await using var content = file.OpenReadStream();
        string hash;
        using (var sha = SHA256.Create())
        {
            hash = Convert.ToHexString(await sha.ComputeHashAsync(content)).ToLowerInvariant();
        }

        var id = "file-mock-" + Guid.NewGuid().ToString("N");
        var created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var metadata = new MockFile(id, file.FileName, file.ContentType ?? "application/octet-stream", file.Length,
            hash, purpose, created, created + 86400 * 30);
        Files[id] = metadata;
        return NativeJson(new OpenAiFileObject(id, "file", file.Length, created, file.FileName, purpose,
            "processed", created + 86400 * 30, null), false);
    }

    [HttpGet("files")]
    public IActionResult ListFiles()
    {
        if (!Enabled) return NotFound();
        var items = Files.Values.Where(file => file.Status == "processed").OrderByDescending(file => file.CreatedAt)
            .Select(file => new OpenAiFileObject(file.Id, "file", file.ContentLength, file.CreatedAt, file.FileName,
                file.Purpose, file.Status, file.ExpiresAt, null)).ToArray();
        return NativeJson(new OpenAiFileListResponse("list", items, items.FirstOrDefault()?.Id,
            items.LastOrDefault()?.Id, false), false);
    }

    [HttpGet("files/{id}")]
    public IActionResult GetFile(string id)
    {
        if (!Enabled) return NotFound();
        return Files.TryGetValue(id, out var file)
            ? NativeJson(new OpenAiFileObject(file.Id, "file", file.ContentLength, file.CreatedAt, file.FileName,
                file.Purpose, file.Status, file.ExpiresAt, null), false)
            : NotFound();
    }

    [HttpGet("files/{id}/content")]
    public IActionResult FileContent(string id)
    {
        if (!Enabled) return NotFound();
        if (!Files.ContainsKey(id) && !id.StartsWith("file-output-", StringComparison.Ordinal)) return NotFound();
        var batchResult = id.StartsWith("file-output-", StringComparison.Ordinal);
        return Content(batchResult
            ? "{\"custom_id\":\"request-1\",\"status\":\"completed\"}\n"
            : "mock file content", batchResult ? "application/jsonl" : "text/plain");
    }

    [HttpDelete("files/{id}")]
    public IActionResult DeleteFile(string id)
    {
        if (!Enabled) return NotFound();
        if (Files.TryGetValue(id, out var file))
        {
            Files[id] = file with { Status = "deleted" };
        }

        return NativeJson(new OpenAiFileDeleteResponse(id, "file", true), false);
    }

    [HttpPost("batches")]
    public async Task<IActionResult> SubmitBatchAsync([FromBody] OpenAiBatchCreateRequest request)
    {
        if (!Enabled) return NotFound();
        var id = "batch-mock-" + Guid.NewGuid().ToString("N");
        var created = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var outputFileId = "file-output-" + Guid.NewGuid().ToString("N");
        Batches[id] = new MockBatch(id, request.InputFileId, request.Endpoint, request.CompletionWindow,
            request.Metadata, created, outputFileId);
        return NativeJson(ToBatchObject(Batches[id]), false);
    }

    [HttpGet("batches")]
    public IActionResult ListBatches()
    {
        if (!Enabled) return NotFound();
        var items = Batches.Values.OrderByDescending(batch => batch.CreatedAt).Select(ToBatchObject).ToArray();
        return NativeJson(new OpenAiBatchListResponse("list", items, items.FirstOrDefault()?.Id,
            items.LastOrDefault()?.Id, false), false);
    }

    [HttpGet("batches/{id}")]
    public IActionResult GetBatch(string id)
    {
        if (!Enabled) return NotFound();
        return Batches.TryGetValue(id, out var batch) ? NativeJson(ToBatchObject(batch), false) : NotFound();
    }

    [HttpPost("batches/{id}/cancel")]
    public IActionResult CancelBatch(string id)
    {
        if (!Enabled) return NotFound();
        if (Batches.TryGetValue(id, out var batch))
        {
            Batches[id] = batch with { Status = "cancelled", CancelledAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        }

        return Batches.TryGetValue(id, out var cancelled) ? NativeJson(ToBatchObject(cancelled), false) : NotFound();
    }

    private static OpenAiBatchObject ToBatchObject(MockBatch batch) => new(batch.Id, "batch", batch.Endpoint,
        batch.InputFileId, batch.CompletionWindow, batch.Status, batch.CreatedAt,
        new BatchRequestCounts(batch.Status == "completed" ? 2 : 0, 0, 2), batch.OutputFileId, null,
        batch.Status == "completed" ? batch.CreatedAt + 1 : null, batch.CancelledAt, null, batch.CreatedAt + 86400,
        batch.Metadata);

    private sealed record MockFile(string Id, string FileName, string ContentType, long ContentLength,
        string ContentSha256, string Purpose, long CreatedAt, long ExpiresAt, string Status = "processed");

    private sealed record MockBatch(string Id, string InputFileId, string Endpoint, string CompletionWindow,
        IReadOnlyDictionary<string, string>? Metadata, long CreatedAt, string OutputFileId,
        string Status = "completed", long? CancelledAt = null);

    private ActionResult NativeJson(object payload, bool anthropic) =>
        Content(JsonSerializer.Serialize(payload, anthropic
            ? Anex.Protocol.Json.AnexJsonOptions.Anthropic
            : Anex.Protocol.Json.AnexJsonOptions.OpenAi), "application/json");

    private async Task WriteEventAsync(string eventType, object payload) =>
        await Response.WriteAsync("event: " + eventType + "\ndata: " + JsonSerializer.Serialize(payload, Anex.Protocol.Json.AnexJsonOptions.OpenAi) + "\n\n");

    private async Task WriteAnthropicEventAsync(string eventType, object payload) =>
        await Response.WriteAsync("event: " + eventType + "\ndata: " + JsonSerializer.Serialize(payload, Anex.Protocol.Json.AnexJsonOptions.Anthropic) + "\n\n");
}
