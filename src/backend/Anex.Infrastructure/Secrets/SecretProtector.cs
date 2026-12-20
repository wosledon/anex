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

using System.Text.Json;
using Anex.Application.Common;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace Anex.Infrastructure.Secrets;

public sealed class DataProtectionSecretProtector(IDataProtectionProvider dataProtection) : ISecretProtector
{
    private readonly IDataProtector _protector = dataProtection.CreateProtector("Anex.SupplierCredentials.v1");

    public Task<string> ProtectAsync(string secret, CancellationToken cancellationToken = default) =>
        Task.FromResult(_protector.Protect(secret));

    public Task<string> UnprotectAsync(string protectedSecret, CancellationToken cancellationToken = default) =>
        Task.FromResult(_protector.Unprotect(protectedSecret));
}

public sealed class EnvironmentSecretProvider(IConfiguration configuration) : ISecretProvider
{
    public string Name => "Environment";

    public Task<string?> GetSecretAsync(string reference, CancellationToken cancellationToken = default)
    {
        var key = "ANEX_SECRET_" + reference.ToUpperInvariant().Replace('-', '_').Replace(':', '_').Replace('.', '_');
        return Task.FromResult(configuration[key]);
    }
}

public sealed class VaultSecretProvider(IHttpClientFactory clients, IConfiguration configuration) : ISecretProvider
{
    public string Name => "Vault";

    public async Task<string?> GetSecretAsync(string reference, CancellationToken cancellationToken = default)
    {
        var address = configuration["SecretProviders:Vault:Address"];
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, address.TrimEnd('/') + "/v1/" + reference.TrimStart('/'));
        var token = configuration["SecretProviders:Vault:Token"];
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Add("X-Vault-Token", token);
        }

        using var response = await clients.CreateClient("vault").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return document.RootElement.TryGetProperty("data", out var data) &&
               data.TryGetProperty("value", out var value) ? value.GetString() : null;
    }

    private sealed class VaultEnvelope
    {
        public VaultData? data { get; set; }
    }

    private sealed class VaultData
    {
        public string? value { get; set; }
    }
}

public sealed class KmsSecretProvider(IHttpClientFactory clients, IConfiguration configuration) : ISecretProvider
{
    public string Name => "Kms";

    public async Task<string?> GetSecretAsync(string reference, CancellationToken cancellationToken = default)
    {
        var address = configuration["SecretProviders:Kms:Address"];
        if (string.IsNullOrWhiteSpace(address))
        {
            return null;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, address.TrimEnd('/') + "/decrypt");
        request.Content = new StringContent(JsonSerializer.Serialize(new { secret_reference = reference }),
            System.Text.Encoding.UTF8, mediaType: "application/json");
        var token = configuration["SecretProviders:Kms:Token"];
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Add("Authorization", "Bearer " + token);
        }

        using var response = await clients.CreateClient("kms").SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
        return document.RootElement.TryGetProperty("plaintext", out var plaintext) ? plaintext.GetString() : null;
    }
}

public sealed class CompositeSecretProvider(IEnumerable<ISecretProvider> providers) : ISecretProvider
{
    private readonly IReadOnlyList<ISecretProvider> _providers = providers.OrderBy(p => p.Name == "Environment" ? 0 : 1).ToArray();

    public string Name => "Composite";

    public async Task<string?> GetSecretAsync(string reference, CancellationToken cancellationToken = default)
    {
        foreach (var provider in _providers)
        {
            var secret = await provider.GetSecretAsync(reference, cancellationToken);
            if (!string.IsNullOrEmpty(secret))
            {
                return secret;
            }
        }

        return null;
    }
}
