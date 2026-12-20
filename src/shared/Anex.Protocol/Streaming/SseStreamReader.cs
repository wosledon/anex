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

using System.Runtime.CompilerServices;
using System.Text;

namespace Anex.Protocol.Streaming;

public static class SseStreamReader
{
    public static async IAsyncEnumerable<SseEvent> ReadAsync(
        Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var data = new List<string>();
        string? eventType = null;
        string? eventId = null;
        int? retry = null;

        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            var sseEvent = SseParser.ParseLine(line, data, ref eventType, ref eventId, ref retry);
            if (sseEvent is not null)
            {
                yield return sseEvent;
            }
        }

        if (data.Count > 0 || eventType is not null || eventId is not null || retry is not null)
        {
            yield return new SseEvent(eventType ?? string.Empty, string.Join('\n', data), eventId, retry);
        }
    }

    public static async IAsyncEnumerable<SseEvent> ReadAsync(
        HttpContent content,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await foreach (var sseEvent in ReadAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            yield return sseEvent;
        }
    }
}
