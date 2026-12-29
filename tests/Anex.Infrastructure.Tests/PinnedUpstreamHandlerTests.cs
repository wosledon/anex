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
// Modified to cover preservation of upstream endpoint query parameters (2026-12-29).

using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Anex.Application.Common;
using Anex.Infrastructure.External;

namespace Anex.Infrastructure.Tests;

public sealed class PinnedUpstreamHandlerTests
{
    [Fact]
    public async Task HandlerPreservesOriginalHostAndDoesNotFollowRedirects()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var requests = new List<string>();
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync(timeout.Token);
            using var stream = client.GetStream();
            var buffer = new byte[4096];
            var text = new StringBuilder();
            int read;
            do
            {
                read = await stream.ReadAsync(buffer, timeout.Token);
                text.Append(Encoding.ASCII.GetString(buffer, 0, read));
            } while (read > 0 && !text.ToString().Contains("\r\n\r\n", StringComparison.Ordinal));
            requests.Add(text.ToString());
            var response = Encoding.ASCII.GetBytes("HTTP/1.1 302 Found\r\nLocation: http://127.0.0.1:" + port + "/redirected\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(response, timeout.Token);
        });

        using var handler = PinnedUpstreamHandler.Create(new DevelopmentEndpointPolicy());
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };
        using var response = await client.GetAsync($"http://localhost:{port}/original", timeout.Token);
        await server;
        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Single(requests);
        Assert.Contains($"Host: localhost:{port}", requests[0], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UpstreamEndpointJoiningPreservesConfiguredQueryParameters()
    {
        var method = typeof(UpstreamTransport).GetMethod("BuildEndpoint", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(method);

        var endpoint = (Uri)method.Invoke(null,
            [new Uri("https://supplier.example/v1?api-version=2024-10-01"), "/v1/chat/completions"])!;

        Assert.Equal("https://supplier.example/v1/chat/completions?api-version=2024-10-01", endpoint.AbsoluteUri);
    }

    [Fact]
    public async Task HandlerRejectsLoopbackWhenProductionPolicyDisablesIt()
    {
        using var handler = PinnedUpstreamHandler.Create(new ProductionEndpointPolicy());
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("http://127.0.0.1:1/"));
    }

    private sealed class DevelopmentEndpointPolicy : IOutboundEndpointPolicy
    {
        public bool AllowLoopback => true;
    }

    private sealed class ProductionEndpointPolicy : IOutboundEndpointPolicy
    {
        public bool AllowLoopback => false;
    }
}
