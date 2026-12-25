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
// Modified to load an optional sign-in provider from client configuration (2026-12-25).

using Anex.Contracts.Auth;
using Microsoft.Extensions.Configuration;

namespace Anex.Client.Core.Configuration;

public static class AnexClientConfigurationLoader
{
    public static AnexClientOptions Load(string? configFile = null)
    {
        var path = configFile
            ?? Environment.GetEnvironmentVariable("ANEX_CONFIG_FILE")
            ?? AnexPaths.DefaultConfigFile;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile(path, optional: true, reloadOnChange: false)
            .AddEnvironmentVariables(prefix: "ANEX_")
            .Build();

        var options = new AnexClientOptions
        {
            GatewayBaseUri = GetUri(configuration, "GatewayBaseUri") ?? new Uri("https://anex.corp.example", UriKind.Absolute),
            Authority = GetUri(configuration, "Authority"),
            ClientId = configuration["ClientId"] ?? "anex-employee",
            ProviderId = configuration["ProviderId"],
            Scope = configuration["Scope"] ?? string.Join(' ', AnexScopes.EmployeeDefaults),
            RedirectUri = configuration["RedirectUri"] ?? "http://127.0.0.1:8788/callback",
            DeviceId = configuration["DeviceId"] ?? Environment.MachineName,
            ClientType = Enum.TryParse<ClientType>(configuration["ClientType"], ignoreCase: true, out var clientType)
                ? clientType
                : ClientType.AnexCli,
            TokenEndpoint = configuration["TokenEndpoint"],
            DeviceAuthorizationEndpoint = configuration["DeviceAuthorizationEndpoint"],
            RevocationEndpoint = configuration["RevocationEndpoint"],
            UserInfoEndpoint = configuration["UserInfoEndpoint"],
            RequestTimeout = GetTimeSpan(configuration, "RequestTimeout") ?? TimeSpan.FromSeconds(100),
            RefreshSkew = GetTimeSpan(configuration, "RefreshSkew") ?? TimeSpan.FromMinutes(1),
            ConnectorPort = GetInt(configuration, "ConnectorPort") ?? 8787,
            CredentialServiceName = configuration["CredentialServiceName"] ?? "Anex Employee Session",
            ConfigDirectory = configuration["ConfigDirectory"],
            DataDirectory = configuration["DataDirectory"],
            AllowInsecureLoopback = GetBool(configuration, "AllowInsecureLoopback") ?? false
        };

        options.Validate();
        return options;
    }

    private static Uri? GetUri(IConfiguration configuration, string key) =>
        Uri.TryCreate(configuration[key], UriKind.Absolute, out var uri) ? uri : null;

    private static TimeSpan? GetTimeSpan(IConfiguration configuration, string key)
    {
        var value = configuration[key];
        return string.IsNullOrWhiteSpace(value) ? null : TimeSpan.Parse(value);
    }

    private static int? GetInt(IConfiguration configuration, string key) =>
        int.TryParse(configuration[key], out var value) ? value : null;

    private static bool? GetBool(IConfiguration configuration, string key) =>
        bool.TryParse(configuration[key], out var value) ? value : null;
}
