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

using System.Diagnostics;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Configuration;
using Anex.Client.Core.Connector;
using Anex.Client.Core.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Diagnostics;

public sealed class DoctorService : IDoctorService
{
    private readonly HttpClient _httpClient;
    private readonly AnexClientOptions _options;
    private readonly ISecureCredentialStore _credentialStore;
    private readonly ITokenService _tokenService;
    private readonly OidcDiscoveryClient _discoveryClient;
    private readonly IConnectorHost _connector;
    private readonly ILogger<DoctorService> _logger;

    public DoctorService(
        HttpClient httpClient,
        AnexClientOptions options,
        ISecureCredentialStore credentialStore,
        ITokenService tokenService,
        OidcDiscoveryClient discoveryClient,
        IConnectorHost connector,
        ILogger<DoctorService>? logger = null)
    {
        _httpClient = httpClient;
        _options = options;
        _credentialStore = credentialStore;
        _tokenService = tokenService;
        _discoveryClient = discoveryClient;
        _connector = connector;
        _logger = logger ?? NullLogger<DoctorService>.Instance;
    }

    public async Task<DoctorReport> RunAsync(CancellationToken cancellationToken = default)
    {
        var checks = new List<DoctorCheck>();
        checks.Add(await CheckAsync("Configuration", async () =>
        {
            _options.Validate();
            return true;
        }));
        checks.Add(await CheckAsync("Credential storage", async () =>
        {
            var key = $"{_options.CredentialServiceName}:{_options.ClientId}:{_options.DeviceId}";
            var credential = await _credentialStore.GetAsync(key, cancellationToken);
            return credential is not null;
        }));
        checks.Add(await CheckAsync("Anex gateway", async () =>
        {
            using var response = await _httpClient.GetAsync(new Uri(_options.GatewayBaseUri, "/health"), cancellationToken);
            return response.IsSuccessStatusCode;
        }));
        checks.Add(await CheckAsync("OIDC discovery", async () =>
        {
            var document = await _discoveryClient.GetAsync(cancellationToken);
            return !string.IsNullOrWhiteSpace(document.TokenEndpoint);
        }));
        checks.Add(await CheckAsync("Token status", async () =>
        {
            var status = await _tokenService.GetStatusAsync(cancellationToken);
            return status.IsAuthenticated && !status.ReplayDetected;
        }));
        checks.Add(await CheckAsync("Loopback connector", () =>
        {
            var status = _connector.Status;
            return Task.FromResult(!status.IsRunning || status.Address?.IsLoopback == true);
        }));
        return new DoctorReport(checks);
    }

    private static async Task<DoctorCheck> CheckAsync(string name, Func<Task<bool>> check)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var success = await check();
            return new DoctorCheck(name, success, success ? "OK" : "Attention required", stopwatch.Elapsed);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or AuthenticationRequiredException or InvalidOperationException)
        {
            return new DoctorCheck(name, false, exception.Message, stopwatch.Elapsed);
        }
    }
}
