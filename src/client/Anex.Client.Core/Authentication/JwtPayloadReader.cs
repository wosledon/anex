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

using System.Text;
using System.Text.Json;

namespace Anex.Client.Core.Authentication;

internal static class JwtPayloadReader
{
    public static DateTimeOffset? GetExpiry(string token)
    {
        var payload = ReadPayload(token);
        return payload is not null
            && payload.Value.TryGetProperty("exp", out var exp)
            && exp.TryGetInt64(out var seconds)
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
    }

    public static IReadOnlyDictionary<string, string> GetStringClaims(string token)
    {
        var payload = ReadPayload(token);
        if (payload is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        var claims = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in payload.Value.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                claims[property.Name] = property.Value.GetString() ?? string.Empty;
            }
        }

        return claims;
    }

    private static JsonElement? ReadPayload(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var document = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            return document.RootElement.Clone();
        }
        catch (Exception exception) when (exception is FormatException or JsonException or ArgumentException)
        {
            return null;
        }
    }
}
