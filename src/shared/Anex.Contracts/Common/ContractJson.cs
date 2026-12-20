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
using System.Text.Json.Serialization;
using Anex.Core.Primitives;

namespace Anex.Contracts.Common;

public static class ContractJson
{
    public static JsonSerializerOptions DefaultOptions { get; } = CreateOptions(JsonNamingPolicy.CamelCase);

    public static JsonSerializerOptions CreateOptions(JsonNamingPolicy? namingPolicy = null)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = namingPolicy ?? JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            AllowTrailingCommas = false
        };

        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: true));
        options.Converters.Add(new TraceIdJsonConverter());
        options.Converters.Add(new ApiVersionJsonConverter());
        return options;
    }
}

public sealed class TraceIdJsonConverter : JsonConverter<TraceId>
{
    public override TraceId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        TraceId.Parse(reader.GetString() ?? string.Empty);

    public override void Write(Utf8JsonWriter writer, TraceId value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}

public sealed class ApiVersionJsonConverter : JsonConverter<ApiVersion>
{
    public override ApiVersion Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        ApiVersion.Parse(reader.GetString() ?? string.Empty);

    public override void Write(Utf8JsonWriter writer, ApiVersion value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());
}
