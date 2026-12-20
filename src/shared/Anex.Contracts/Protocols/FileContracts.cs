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

public enum FileStatus
{
    Pending,
    Processing,
    Processed,
    Failed,
    Deleted,
    Expired
}

public sealed record FileUploadMetadataRequest(
    [property: JsonPropertyName("purpose")] string Purpose,
    [property: JsonPropertyName("fileName")] string FileName,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("contentLength")] long ContentLength,
    [property: JsonPropertyName("contentSha256")] string ContentSha256,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record FileMetadataResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("fileName")] string FileName,
    [property: JsonPropertyName("contentType")] string ContentType,
    [property: JsonPropertyName("contentLength")] long ContentLength,
    [property: JsonPropertyName("contentSha256")] string ContentSha256,
    [property: JsonPropertyName("purpose")] string Purpose,
    [property: JsonPropertyName("status")] FileStatus Status,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null,
    [property: JsonPropertyName("statusDetails")] string? StatusDetails = null,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record FileQueryRequest(
    [property: JsonPropertyName("purpose")] string? Purpose = null,
    [property: JsonPropertyName("status")] FileStatus? Status = null,
    [property: JsonPropertyName("limit")] int? Limit = null,
    [property: JsonPropertyName("after")] string? After = null,
    [property: JsonPropertyName("before")] string? Before = null,
    [property: JsonPropertyName("order")] string? Order = null);

public sealed record FileListResponse(
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("data")] IReadOnlyList<FileMetadataResponse> Data,
    [property: JsonPropertyName("firstId")] string? FirstId = null,
    [property: JsonPropertyName("lastId")] string? LastId = null,
    [property: JsonPropertyName("hasMore")] bool HasMore = false);

public sealed record FileDeleteResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("deleted")] bool Deleted,
    [property: JsonPropertyName("deletedAt")] DateTimeOffset? DeletedAt = null);

// Backend-only mapping metadata. Employee-facing file responses must not include this record.
public sealed record SupplierFileMapping(
    [property: JsonPropertyName("anexFileId")] string AnexFileId,
    [property: JsonPropertyName("supplierId")] string SupplierId,
    [property: JsonPropertyName("supplierFileId")] string SupplierFileId,
    [property: JsonPropertyName("purpose")] string Purpose,
    [property: JsonPropertyName("status")] FileStatus Status,
    [property: JsonPropertyName("contentSha256")] string ContentSha256,
    [property: JsonPropertyName("createdAt")] DateTimeOffset CreatedAt,
    [property: JsonPropertyName("expiresAt")] DateTimeOffset? ExpiresAt = null);

public sealed record OpenAiFileUploadRequest(
    [property: JsonPropertyName("purpose")] string Purpose,
    [property: JsonPropertyName("filename")] string FileName,
    [property: JsonPropertyName("content_type")] string ContentType,
    [property: JsonPropertyName("content_length")] long ContentLength,
    [property: JsonPropertyName("content_sha256")] string ContentSha256,
    [property: JsonPropertyName("metadata")] IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record OpenAiFileObject(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("bytes")] long Bytes,
    [property: JsonPropertyName("created_at")] long CreatedAt,
    [property: JsonPropertyName("filename")] string FileName,
    [property: JsonPropertyName("purpose")] string Purpose,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("expires_at")] long? ExpiresAt = null,
    [property: JsonPropertyName("status_details")] string? StatusDetails = null);

public sealed record OpenAiFileListResponse(
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("data")] IReadOnlyList<OpenAiFileObject> Data,
    [property: JsonPropertyName("first_id")] string? FirstId = null,
    [property: JsonPropertyName("last_id")] string? LastId = null,
    [property: JsonPropertyName("has_more")] bool HasMore = false);

public sealed record OpenAiFileDeleteResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("object")] string Object,
    [property: JsonPropertyName("deleted")] bool Deleted);
