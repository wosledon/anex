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

using System.Net.Http.Headers;
using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.ClientConfiguration;
using Anex.Client.Core.Configuration;
using Anex.Client.Core.Connector;
using Anex.Client.Core.Diagnostics;
using Anex.Client.Core.Events;
using Anex.Client.Core.Security;
using Anex.Client.Core.Workspace;
using Anex.Core.Primitives;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core;

public sealed class AnexClientServices : IAnexClient
{
    private readonly HttpClient _apiHttpClient;
    private readonly HttpClient _connectorHttpClient;

    private AnexClientServices(
        AnexClientOptions options,
        HttpClient apiHttpClient,
        HttpClient connectorHttpClient,
        IAuthenticationService authentication,
        ITokenService tokens,
        IAnexApiClient api,
        IConnectorHost connector,
        IWorkspaceService workspace,
        IEventUploadService events,
        IClientConfigurationService clientConfiguration,
        IDoctorService doctor)
    {
        Options = options;
        _apiHttpClient = apiHttpClient;
        _connectorHttpClient = connectorHttpClient;
        Authentication = authentication;
        Tokens = tokens;
        Api = api;
        Connector = connector;
        Workspace = workspace;
        Events = events;
        ClientConfiguration = clientConfiguration;
        Doctor = doctor;
    }

    public AnexClientOptions Options { get; }

    public IAuthenticationService Authentication { get; }

    public ITokenService Tokens { get; }

    public IAnexApiClient Api { get; }

    public IConnectorHost Connector { get; }

    public IWorkspaceService Workspace { get; }

    public IEventUploadService Events { get; }

    public IClientConfigurationService ClientConfiguration { get; }

    public IDoctorService Doctor { get; }

    public async ValueTask DisposeAsync()
    {
        await Connector.StopAsync();
        _apiHttpClient.Dispose();
        _connectorHttpClient.Dispose();
    }

    public static IAnexClient Create(
        AnexClientOptions options,
        ISecureCredentialStore? credentialStore = null,
        ILoggerFactory? loggerFactory = null)
    {
        options.Validate();
        var innerLoggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        var safeLoggerFactory = new RedactingLoggerFactory(innerLoggerFactory);
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AutomaticDecompression = System.Net.DecompressionMethods.All
        };
        var apiHttpClient = new HttpClient(handler, disposeHandler: false)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        apiHttpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        var connectorHttpClient = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = System.Net.DecompressionMethods.None
        }, disposeHandler: true)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };

        var store = credentialStore ?? new OsCredentialStore();
        var clock = SystemClock.Instance;
        var discoveryClient = new OidcDiscoveryClient(
            apiHttpClient,
            options,
            safeLoggerFactory.CreateLogger<OidcDiscoveryClient>());
        var tokenService = new TokenService(
            apiHttpClient,
            options,
            store,
            clock,
            safeLoggerFactory.CreateLogger<TokenService>(),
            discoveryClient);
        var authentication = new AuthenticationService(
            apiHttpClient,
            options,
            discoveryClient,
            tokenService,
            logger: safeLoggerFactory.CreateLogger<AuthenticationService>());
        var api = new AnexApiClient(
            apiHttpClient,
            options,
            tokenService,
            safeLoggerFactory.CreateLogger<AnexApiClient>());
        var connector = new LoopbackConnectorHost(connectorHttpClient, options, tokenService);
        var workspace = new WorkspaceService(
            api,
            tokenService,
            options.ClientType,
            safeLoggerFactory.CreateLogger<WorkspaceService>());
        var dataDirectory = AnexPaths.EnsureDirectory(options.DataDirectory ?? AnexPaths.LocalDataDirectory);
        var queue = new EventQueueStore(
            Path.Combine(dataDirectory, "events"),
            new DataProtectionEventProtector(Path.Combine(dataDirectory, "keys")));
        var events = new EventUploadService(queue, api, logger: safeLoggerFactory.CreateLogger<EventUploadService>());
        var clientConfiguration = new ClientConfigurationService(
            options,
            connector,
            safeLoggerFactory.CreateLogger<ClientConfigurationService>());
        var doctor = new DoctorService(
            apiHttpClient,
            options,
            store,
            tokenService,
            discoveryClient,
            connector,
            safeLoggerFactory.CreateLogger<DoctorService>());

        return new AnexClientServices(
            options,
            apiHttpClient,
            connectorHttpClient,
            authentication,
            tokenService,
            api,
            connector,
            workspace,
            events,
            clientConfiguration,
            doctor);
    }
}
