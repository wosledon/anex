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

using System.Text.Json;
using Anex.Client.Core.Configuration;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Authentication;

public sealed class OidcDiscoveryClient
{
    private readonly HttpClient _httpClient;
    private readonly AnexClientOptions _options;
    private readonly ILogger<OidcDiscoveryClient> _logger;
    private OidcDiscoveryDocument? _document;
    private readonly SemaphoreSlim _sync = new(1, 1);

    public OidcDiscoveryClient(HttpClient httpClient, AnexClientOptions options, ILogger<OidcDiscoveryClient>? logger = null)
    {
        _httpClient = httpClient;
        _options = options;
        _logger = logger ?? NullLogger<OidcDiscoveryClient>.Instance;
    }

    public async Task<OidcDiscoveryDocument> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_document is not null)
        {
            return _document;
        }

        await _sync.WaitAsync(cancellationToken);
        try
        {
            if (_document is null)
            {
                using var response = await _httpClient.GetAsync(_options.DiscoveryAddress, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    throw new AuthenticationRequiredException($"OIDC discovery failed with status {(int)response.StatusCode}.");
                }

                _document = await JsonSerializer.DeserializeAsync<OidcDiscoveryDocument>(
                    await response.Content.ReadAsStreamAsync(cancellationToken),
                    ContractJson.DefaultOptions,
                    cancellationToken) ?? throw new AuthenticationRequiredException("OIDC discovery returned an invalid document.");
                _logger.LogInformation("OIDC discovery loaded from {Issuer}.", _document.Issuer);
            }

            return _document;
        }
        finally
        {
            _sync.Release();
        }
    }
}
