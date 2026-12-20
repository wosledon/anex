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

using System.Text.Json.Serialization;

namespace Anex.Contracts.Protocols;

public enum BatchStatus
{
    Validating,
    InProgress,
    Completed,
    Failed,
    Cancelling,
    Cancelled,
    Expired
}

public sealed record BatchRequestCounts(
    [property: JsonPropertyName("completed")] int Completed,
    [property: JsonPropertyName("failed")] int Failed,
    [property: JsonPropertyName("total")] int Total);

public sealed record BatchSubmitRequest(
    [property: JsonPropertyName("inputFileId")] string InputFileId,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("completionWindow")] string CompletionWindow,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record BatchSubmitResponse(
    [property: JsonPropertyName("batchId")] string BatchId,
    [property: JsonPropertyName("status")] BatchStatus Status,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null);

public sealed record BatchStatusResponse(
    [property: JsonPropertyName("batchId")] string BatchId,
    [property: JsonPropertyName("status")] BatchStatus Status,
    [property: JsonPropertyName("requestCounts")] BatchRequestCounts RequestCounts,
    [property: JsonPropertyName("inputFileId")] string InputFileId,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("outputFileId")] string? OutputFileId = null,
    [property: JsonPropertyName("errorFileId")] string? ErrorFileId = null,
    [property: JsonPropertyName("completedAt")] DateTimeOffset? CompletedAt = null,
    [property: JsonPropertyName("failedAt")] DateTimeOffset? FailedAt = null,
    [property: JsonPropertyName("cancelledAt")] DateTimeOffset? CancelledAt = null,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record BatchResultSummary(
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("succeeded")] int Succeeded,
    [property: JsonPropertyName("failed")] int Failed,
    [property: JsonPropertyName("cancelled")] int Cancelled,
    [property: JsonPropertyName("inputTokens")] long InputTokens,
    [property: JsonPropertyName("outputTokens")] long OutputTokens,
    [property: JsonPropertyName("totalTokens")] long TotalTokens);

public sealed record BatchResultItem(
    [property: JsonPropertyName("customId")] string? CustomId,
    [property: JsonPropertyName("requestIndex")] int RequestIndex,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("responseId")] string? ResponseId = null,
    [property: JsonPropertyName("usage")] Anex.Contracts.Telemetry.TokenUsage? Usage = null,
    [property: JsonPropertyName("errorCode")] string? ErrorCode = null,
    [property: JsonPropertyName("errorMessage")] string? ErrorMessage = null,
    [property: JsonPropertyName("inputHash")] string? InputHash = null,
    [property: JsonPropertyName("outputHash")] string? OutputHash = null,
    [property: JsonPropertyName("outputFileId")] string? OutputFileId = null,
    [property: JsonPropertyName("errorFileId")] string? ErrorFileId = null);

public sealed record BatchResultResponse(
    [property: JsonPropertyName("batchId")] string BatchId,
    [property: JsonPropertyName("status")] BatchStatus Status,
    [property: JsonPropertyName("summary")] BatchResultSummary Summary,
    [property: JsonPropertyName("outputFileId")] string? OutputFileId = null,
    [property: JsonPropertyName("errorFileId")] string? ErrorFileId = null,
    [property: JsonPropertyName("items")] IReadOnlyList<BatchResultItem>? Items = null,
    [property: JsonPropertyName("resultPageToken")] string? ResultPageToken = null);

public sealed record BatchRetryRequest(
    [property: JsonPropertyName("batchId")] string BatchId,
    [property: JsonPropertyName("requestIds")] IReadOnlyList<string>? RequestIds = null,
    [property: JsonPropertyName("reason")] string? Reason = null);

public sealed record BatchRetryResponse(
    [property: JsonPropertyName("retryBatchId")] string RetryBatchId,
    [property: JsonPropertyName("status")] BatchStatus Status,
    [property: JsonPropertyName("acceptedCount")] int AcceptedCount,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt);

public sealed record OpenAiBatchCreateRequest(
    [property: JsonPropertyName("input_file_id")] string InputFileId,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("completion_window")] string CompletionWindow,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record OpenAiBatchObject(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("endpoint")] string Endpoint,
    [property: JsonPropertyName("input_file_id")] string InputFileId,
    [property: JsonPropertyName("completion_window")] string CompletionWindow,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("created_at")] long CreatedAt,
    [property: JsonPropertyName("request_counts")] BatchRequestCounts RequestCounts,
    [property: JsonPropertyName("output_file_id")] string? OutputFileId = null,
    [property: JsonPropertyName("error_file_id")] string? ErrorFileId = null,
    [property: JsonPropertyName("completed_at")] long? CompletedAt = null,
    [property: JsonPropertyName("cancelled_at")] long? CancelledAt = null,
    [property: JsonPropertyName("failed_at")] long? FailedAt = null,
    [property: JsonPropertyName("expires_at")] long? ExpiresAt = null,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record OpenAiBatchListResponse(
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("data")] IReadOnlyList<OpenAiBatchObject> Data,
    [property: JsonPropertyName("first_id")] string? FirstId = null,
    [property: JsonPropertyName("last_id")] string? LastId = null,
    [property: JsonPropertyName("has_more")] bool HasMore = false);
