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

using System.Net;
using System.Text;
using Anex.Core.Primitives;
using Anex.Protocol.Http;
using Anex.Protocol.Streaming;
using Microsoft.AspNetCore.Http;

namespace Anex.Protocol.Tests;

public sealed class HttpAndSseTests
{
    [Fact]
    public void TraceHeaders_RoundTripAndGenerateWhenMissing()
    {
        var traceId = TraceId.New();
        var context = new DefaultHttpContext();
        context.Request.Headers[HttpTraceHeaders.TraceId] = traceId.Value;

        var read = HttpTraceHeaders.ReadOrCreate(context.Request);
        HttpTraceHeaders.Write(context.Response, read);

        Assert.Equal(traceId, read);
        Assert.Equal(traceId.Value, context.Response.Headers[HttpTraceHeaders.TraceId]);

        var missing = new DefaultHttpContext();
        var created = HttpTraceHeaders.ReadOrCreate(missing.Request);
        Assert.True(created.IsValid);
        Assert.NotEqual(default, created);
    }

    [Fact]
    public void TraceHeaders_ReadAndWriteHttpResponseMessage()
    {
        var traceId = TraceId.New();
        using var response = new HttpResponseMessage(HttpStatusCode.OK);

        HttpTraceHeaders.Write(response, traceId);

        Assert.True(HttpTraceHeaders.TryRead(response, out var read));
        Assert.Equal(traceId, read);
        Assert.Equal(traceId.Value, response.Headers.GetValues(HttpTraceHeaders.TraceId).Single());
    }

    [Fact]
    public void SseParser_ReadsCommentsMultilineDataIdsAndDone()
    {
        var content = ": heartbeat\r\nevent: message\r\nid: 7\r\ndata: first\r\ndata: second\r\n\r\ndata: [DONE]\r\n\r\n";

        var events = SseParser.Parse(content);

        Assert.Equal(2, events.Count);
        Assert.Equal("message", events[0].Event);
        Assert.Equal("first\nsecond", events[0].Data);
        Assert.Equal("7", events[0].Id);
        Assert.True(events[1].IsDone);
    }

    [Fact]
    public async Task SseStreamReader_ReadsChunkedEvents()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("data: one\n\ndata: two\n\n"));
        var events = new List<SseEvent>();

        await foreach (var sseEvent in SseStreamReader.ReadAsync(stream))
        {
            events.Add(sseEvent);
        }

        Assert.Equal(["one", "two"], events.Select(item => item.Data));
    }

    [Fact]
    public async Task SseStreamReader_ObservesCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("data: one\n\n"));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in SseStreamReader.ReadAsync(stream, cancellation.Token))
            {
            }
        });
    }
}
