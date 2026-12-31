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

using System.Text.Json.Serialization;
using Anex.Contracts.Common;

namespace Anex.Contracts.Telemetry;

public sealed record PersonalActivityPage(
    [property: JsonPropertyName("records")] PagedResponse<PersonalActivityRecord> Records,
    [property: JsonPropertyName("todayCount")] long TodayCount,
    [property: JsonPropertyName("successRate")] decimal? SuccessRate,
    [property: JsonPropertyName("todayCost")] Money TodayCost);

public sealed record PersonalActivityRecord(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("resource")] string Resource,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("tokens")] long Tokens,
    [property: JsonPropertyName("cost")] Money? Cost,
    [property: JsonPropertyName("durationMilliseconds")] long DurationMilliseconds,
    [property: JsonPropertyName("traceId")] string TraceId,
    [property: JsonPropertyName("resourceId")] string ResourceId,
    [property: JsonPropertyName("version")] string? Version,
    [property: JsonPropertyName("errorCode")] string? ErrorCode);
