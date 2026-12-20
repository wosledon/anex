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
using System.Security.Cryptography;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Configuration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Anex.Client.Core.Connector;

public sealed class LoopbackConnectorHost : IConnectorHost
{
    private readonly HttpClient _upstreamClient;
    private readonly AnexClientOptions _options;
    private readonly ITokenService _tokenService;
    private readonly SemaphoreSlim _sync = new(1, 1);
    private WebApplication? _application;
    private ConnectorStatus _status = ConnectorStatus.Stopped;

    public LoopbackConnectorHost(HttpClient upstreamClient, AnexClientOptions options, ITokenService tokenService)
    {
        _upstreamClient = upstreamClient;
        _options = options;
        _tokenService = tokenService;
    }

    public event EventHandler<ConnectorStatus>? StateChanged;

    public ConnectorStatus Status => _status;

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        StartAsync(_options.ConnectorPort, cancellationToken);

    public async Task StartAsync(int port, CancellationToken cancellationToken = default)
    {
        if (port is < 0 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(port));
        }

        await _sync.WaitAsync(cancellationToken);
        try
        {
            if (_application is not null)
            {
                return;
            }

            var builder = WebApplication.CreateBuilder(new WebApplicationOptions
            {
                EnvironmentName = "Production",
                ContentRootPath = AppContext.BaseDirectory,
                ApplicationName = typeof(LoopbackConnectorHost).Assembly.GetName().Name
            });
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(server =>
            {
                server.Listen(IPAddress.Loopback, port);
                server.Limits.MaxRequestBodySize = 100 * 1024 * 1024;
                server.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(5);
            });
            var connectorKey = GenerateConnectorKey();
            var handler = new ConnectorEndpointHandler(_upstreamClient, _options, _tokenService, connectorKey);
            var app = builder.Build();
            app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                await next(context);
            });
            app.Run(handler.HandleAsync);
            await app.StartAsync(cancellationToken);
            var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
            var address = addresses?.Addresses.FirstOrDefault();
            var uri = Uri.TryCreate(address, UriKind.Absolute, out var parsed) ? parsed : null;
            _application = app;
            _status = new ConnectorStatus(true, uri, uri?.Port ?? port, connectorKey);
            StateChanged?.Invoke(this, _status);
        }
        catch
        {
            _application = null;
            _status = ConnectorStatus.Stopped;
            StateChanged?.Invoke(this, _status);
            throw;
        }
        finally
        {
            _sync.Release();
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        await _sync.WaitAsync(cancellationToken);
        try
        {
            if (_application is null)
            {
                return;
            }

            await _application.StopAsync(cancellationToken);
            await _application.DisposeAsync();
            _application = null;
            _status = ConnectorStatus.Stopped;
            StateChanged?.Invoke(this, _status);
        }
        finally
        {
            _sync.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _upstreamClient.Dispose();
        _sync.Dispose();
    }

    private static string GenerateConnectorKey() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
