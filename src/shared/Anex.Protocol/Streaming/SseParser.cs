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

using System.Globalization;

namespace Anex.Protocol.Streaming;

public static class SseParser
{
    public static IReadOnlyList<SseEvent> Parse(string content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var events = new List<SseEvent>();
        var data = new List<string>();
        string? eventType = null;
        string? eventId = null;
        int? retry = null;

        foreach (var line in EnumerateLines(content))
        {
            if (line.Length == 0)
            {
                Dispatch();
                continue;
            }

            if (line[0] == ':')
            {
                continue;
            }

            var colon = line.IndexOf(':');
            var field = colon < 0 ? line : line[..colon];
            var value = colon < 0 ? string.Empty : line[(colon + 1)..];
            if (value.StartsWith(' '))
            {
                value = value[1..];
            }

            switch (field)
            {
                case "event":
                    eventType = value;
                    break;
                case "data":
                    data.Add(value);
                    break;
                case "id":
                    if (!value.Contains('\0'))
                    {
                        eventId = value;
                    }

                    break;
                case "retry":
                    if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds))
                    {
                        retry = milliseconds;
                    }

                    break;
            }
        }

        Dispatch();
        return events;

        void Dispatch()
        {
            if (data.Count == 0 && eventType is null && eventId is null && retry is null)
            {
                return;
            }

            events.Add(new SseEvent(
                eventType ?? string.Empty,
                string.Join('\n', data),
                eventId,
                retry));
            data.Clear();
            eventType = null;
            eventId = null;
            retry = null;
        }
    }

    public static SseEvent? ParseLine(
        string line,
        List<string> data,
        ref string? eventType,
        ref string? eventId,
        ref int? retry)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(data);

        if (line.Length == 0)
        {
            var hasData = data.Count > 0 || eventType is not null || eventId is not null || retry is not null;
            if (!hasData)
            {
                return null;
            }

            var result = new SseEvent(eventType ?? string.Empty, string.Join('\n', data), eventId, retry);
            data.Clear();
            eventType = null;
            eventId = null;
            retry = null;
            return result;
        }

        if (line[0] == ':')
        {
            return null;
        }

        var colon = line.IndexOf(':');
        var field = colon < 0 ? line : line[..colon];
        var value = colon < 0 ? string.Empty : line[(colon + 1)..];
        if (value.StartsWith(' '))
        {
            value = value[1..];
        }

        switch (field)
        {
            case "event":
                eventType = value;
                break;
            case "data":
                data.Add(value);
                break;
            case "id":
                if (!value.Contains('\0'))
                {
                    eventId = value;
                }

                break;
            case "retry":
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds))
                {
                    retry = milliseconds;
                }

                break;
        }

        return null;
    }

    private static IEnumerable<string> EnumerateLines(string content)
    {
        var normalized = content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return normalized.Split('\n');
    }
}
