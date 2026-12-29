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
// Modified to support an optional configured sign-in provider (2026-12-25).

using Anex.Contracts.Auth;

namespace Anex.Client.Core.Configuration;

public sealed record AnexClientOptions
{
    public Uri GatewayBaseUri { get; init; } = new("https://anex.corp.example", UriKind.Absolute);

    public Uri? Authority { get; init; }

    public string ClientId { get; init; } = "anex-employee";

    public string? ProviderId { get; init; }

    public string Scope { get; init; } = string.Join(' ', AnexScopes.EmployeeDefaults);

    public string RedirectUri { get; init; } = "http://127.0.0.1:8788/callback";

    public string DeviceId { get; init; } = Environment.MachineName;

    public ClientType ClientType { get; init; } = ClientType.AnexCli;

    public string? TokenEndpoint { get; init; }

    public string? DeviceAuthorizationEndpoint { get; init; }

    public string? RevocationEndpoint { get; init; }

    public string? UserInfoEndpoint { get; init; }

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(100);

    public TimeSpan RefreshSkew { get; init; } = TimeSpan.FromMinutes(1);

    public int ConnectorPort { get; init; } = 8787;

    public string CredentialServiceName { get; init; } = "Anex Employee Session";

    public string? ConfigDirectory { get; init; }

    public string? DataDirectory { get; init; }

    public bool AllowInsecureLoopback { get; init; }

    public string AuthorizationEndpoint => BuildEndpoint(Authority ?? GatewayBaseUri, "/oauth/authorize");

    public string EffectiveTokenEndpoint => TokenEndpoint ?? BuildEndpoint(Authority ?? GatewayBaseUri, "/oauth/token");

    public string EffectiveDeviceAuthorizationEndpoint =>
        DeviceAuthorizationEndpoint ?? BuildEndpoint(Authority ?? GatewayBaseUri, "/oauth/device_authorization");

    public string EffectiveRevocationEndpoint =>
        RevocationEndpoint ?? BuildEndpoint(Authority ?? GatewayBaseUri, "/oauth/revoke");

    public string EffectiveUserInfoEndpoint =>
        UserInfoEndpoint ?? BuildEndpoint(Authority ?? GatewayBaseUri, "/oauth/userinfo");

    public string DiscoveryAddress => BuildEndpoint(Authority ?? GatewayBaseUri, "/.well-known/openid-configuration");

    public void Validate()
    {
        if (!GatewayBaseUri.IsAbsoluteUri || (GatewayBaseUri.Scheme != "https" && GatewayBaseUri.Scheme != "http"))
        {
            throw new InvalidOperationException("GatewayBaseUri must be an absolute HTTP(S) URI.");
        }

        if (GatewayBaseUri.Scheme == "http" && !GatewayBaseUri.IsLoopback)
        {
            throw new InvalidOperationException("Insecure gateway URLs are allowed only for loopback development.");
        }

        if (Authority is not null && (!Authority.IsAbsoluteUri || (Authority.Scheme != "https" && Authority.Scheme != "http")))
        {
            throw new InvalidOperationException("Authority must be an absolute HTTP(S) URI.");
        }

        if (Authority is { Scheme: "http", IsLoopback: false })
        {
            throw new InvalidOperationException("Insecure authority URLs are allowed only for loopback development.");
        }

        if (string.IsNullOrWhiteSpace(ClientId))
        {
            throw new InvalidOperationException("ClientId is required.");
        }

        if (string.IsNullOrWhiteSpace(Scope))
        {
            throw new InvalidOperationException("Scope is required.");
        }

        if (!Uri.TryCreate(RedirectUri, UriKind.Absolute, out var redirect) || !redirect.IsLoopback)
        {
            throw new InvalidOperationException("RedirectUri must use a loopback HTTP address.");
        }

        if (ConnectorPort is < 0 or > 65535)
        {
            throw new InvalidOperationException("ConnectorPort must be between 0 and 65535.");
        }

        if (RequestTimeout <= TimeSpan.Zero || RefreshSkew < TimeSpan.Zero)
        {
            throw new InvalidOperationException("Timeout and refresh skew values are invalid.");
        }
    }

    private static string BuildEndpoint(Uri baseUri, string path)
    {
        var builder = new UriBuilder(baseUri);
        builder.Path = builder.Path.TrimEnd('/') + path;
        builder.Query = string.Empty;
        builder.Fragment = string.Empty;
        return builder.Uri.AbsoluteUri;
    }
}
