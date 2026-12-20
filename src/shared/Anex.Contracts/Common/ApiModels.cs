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
using Anex.Core.Primitives;

namespace Anex.Contracts.Common;

public sealed record PagedResponse<T>(
    [property: JsonPropertyName("items")] IReadOnlyList<T> Items,
    [property: JsonPropertyName("page")] int Page,
    [property: JsonPropertyName("pageSize")] int PageSize,
    [property: JsonPropertyName("totalCount")] long TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)((TotalCount + PageSize - 1) / PageSize);

    public bool HasPrevious => Page > 1;

    public bool HasNext => Page < TotalPages;

    public static PagedResponse<T> From(Page<T> page) => new(page.Items, page.PageNumber, page.PageSize, page.TotalCount);
}

public sealed record OperationResponse(
    [property: JsonPropertyName("operationId")] string OperationId,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("message")] string? Message = null);

public sealed record DeleteResponse(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("deleted")] bool Deleted);

public sealed record ValidationErrorResponse(
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("errors")] IReadOnlyDictionary<string, string[]> Errors);

public sealed record HealthResponse(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("version")] ApiVersion Version,
    [property: JsonPropertyName("traceId")] TraceId TraceId,
    [property: JsonPropertyName("checkedAt")] DateTimeOffset CheckedAt);

public enum EntityStatus
{
    Active,
    Inactive,
    Disabled,
    Deleted,
    Maintenance,
    Deprecated
}
