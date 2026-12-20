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

using System.Net;
using System.Net.Sockets;
using Anex.Application.Common;

namespace Anex.Infrastructure.External;

public sealed class PinnedUpstreamClient(HttpClient client)
{
    public HttpClient Client { get; } = client;
}

public static class PinnedUpstreamHandler
{
    public static SocketsHttpHandler Create(IOutboundEndpointPolicy endpointPolicy)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        };
        handler.ConnectCallback = (context, cancellationToken) => ConnectValidatedAsync(context, endpointPolicy, cancellationToken);
        return handler;
    }

    private static async ValueTask<Stream> ConnectValidatedAsync(SocketsHttpConnectionContext context,
        IOutboundEndpointPolicy endpointPolicy, CancellationToken cancellationToken)
    {
        var addresses = OutboundEndpointValidator.ResolveAndValidate(context.DnsEndPoint.Host, endpointPolicy.AllowLoopback);
        Exception? lastError = null;
        foreach (var address in addresses)
        {
            var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellationToken);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException)
            {
                lastError = exception;
                socket.Dispose();
                if (exception is OperationCanceledException) throw;
            }
        }

        throw new HttpRequestException("No validated upstream address could be reached.", lastError);
    }
}
