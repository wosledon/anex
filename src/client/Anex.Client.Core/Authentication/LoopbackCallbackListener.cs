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
// Modified to keep waiting after unrelated loopback browser requests (2026-12-29).

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Anex.Client.Core.Authentication;

public sealed class LoopbackCallbackListener : IDisposable
{
    private readonly TcpListener _listener;
    private readonly string _path;
    private readonly CancellationTokenSource _dispose = new();
    private Task<AuthorizationCallbackResult>? _waitTask;

    public LoopbackCallbackListener(Uri redirectUri)
    {
        if (!redirectUri.IsLoopback || redirectUri.Scheme != Uri.UriSchemeHttp)
        {
            throw new ArgumentException("The redirect URI must be an HTTP loopback address.", nameof(redirectUri));
        }

        RedirectUri = redirectUri;
        _path = string.IsNullOrEmpty(redirectUri.AbsolutePath) ? "/callback" : redirectUri.AbsolutePath;
        _listener = new TcpListener(IPAddress.Loopback, redirectUri.Port);
        _listener.Start();
        RedirectUri = new UriBuilder(redirectUri) { Port = ((IPEndPoint)_listener.LocalEndpoint).Port }.Uri;
    }

    public Uri RedirectUri { get; }

    public Task<AuthorizationCallbackResult> WaitAsync(string expectedState, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        _waitTask ??= AcceptAsync(expectedState, timeout, cancellationToken);
        return _waitTask;
    }

    private async Task<AuthorizationCallbackResult> AcceptAsync(
        string expectedState,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _dispose.Token);
        timeoutSource.CancelAfter(timeout);
        try
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync(timeoutSource.Token);
                await using var stream = client.GetStream();
                var result = await ReadCallbackAsync(stream, expectedState, timeoutSource.Token);
                if (result is not null)
                {
                    return result;
                }
            }
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The browser sign-in callback timed out.");
        }
    }

    private async Task<AuthorizationCallbackResult?> ReadCallbackAsync(
        Stream stream,
        string expectedState,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length, buffer.Length - length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            length += read;
            var text = Encoding.ASCII.GetString(buffer, 0, length);
            var headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (headerEnd < 0)
            {
                continue;
            }

            var requestLine = text[..text.IndexOf("\r\n", StringComparison.Ordinal)];
            var parts = requestLine.Split(' ');
            if (parts.Length < 2)
            {
                await WriteResponseAsync(stream, 400, "Bad Request", cancellationToken);
                throw new AuthenticationRequiredException("The browser callback was malformed.");
            }

            var callbackUri = new Uri(RedirectUri, parts[1]);
            if (!string.Equals(callbackUri.AbsolutePath, _path, StringComparison.Ordinal))
            {
                await WriteResponseAsync(stream, 404, "Not Found", cancellationToken);
                return null;
            }

            var query = ParseQuery(callbackUri.Query);
            var state = query.GetValueOrDefault("state") ?? string.Empty;
            if (!FixedTimeEquals(state, expectedState))
            {
                await WriteResponseAsync(stream, 400, "Invalid State", cancellationToken);
                throw new AuthenticationRequiredException("The browser callback state did not match the login request.");
            }

            var error = query.GetValueOrDefault("error");
            var code = query.GetValueOrDefault("code");
            await WriteResponseAsync(
                stream,
                error is null && !string.IsNullOrEmpty(code) ? 200 : 400,
                error is null ? "Sign-in Complete" : "Sign-in Failed",
                cancellationToken);
            if (error is not null)
            {
                throw new AuthenticationRequiredException($"The identity provider returned sign-in error '{error}'.");
            }

            if (string.IsNullOrEmpty(code))
            {
                throw new AuthenticationRequiredException("The identity provider did not return an authorization code.");
            }

            return new AuthorizationCallbackResult(code, state);
        }

        await WriteResponseAsync(stream, 400, "Bad Request", cancellationToken);
        throw new AuthenticationRequiredException("The browser callback was incomplete.");
    }

    private static IReadOnlyDictionary<string, string> ParseQuery(string query)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = item.Split('=', 2);
            if (parts.Length == 2)
            {
                values[Uri.UnescapeDataString(parts[0])] = Uri.UnescapeDataString(parts[1].Replace('+', ' '));
            }
        }

        return values;
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private static async Task WriteResponseAsync(Stream stream, int statusCode, string title, CancellationToken cancellationToken)
    {
        var body = Encoding.UTF8.GetBytes($"<!doctype html><html><head><title>{title}</title></head><body><h1>{title}</h1><p>You can close this window and return to Anex.</p></body></html>");
        var header = Encoding.ASCII.GetBytes($"HTTP/1.1 {statusCode} {title}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(body, cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    public void Dispose()
    {
        _dispose.Cancel();
        _listener.Stop();
        _dispose.Dispose();
    }
}

public sealed record AuthorizationCallbackResult(string Code, string State);
