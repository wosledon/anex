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

public sealed record ProblemDetails(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("status")] int Status,
    [property: JsonPropertyName("detail")] string? Detail = null,
    [property: JsonPropertyName("instance")] string? Instance = null,
    [property: JsonPropertyName("traceId")] TraceId TraceId = default,
    [property: JsonPropertyName("code")] string? Code = null,
    [property: JsonPropertyName("errors")] IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static ProblemDetails Create(
        int status,
        string title,
        string type,
        TraceId traceId,
        string? detail = null,
        string? instance = null,
        string? code = null,
        IReadOnlyDictionary<string, string[]>? errors = null) =>
        new(type, title, status, detail, instance, traceId, code, errors);
}
