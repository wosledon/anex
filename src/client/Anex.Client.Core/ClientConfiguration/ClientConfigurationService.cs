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
using System.Text.Json.Nodes;
using Anex.Client.Core.Configuration;
using Anex.Client.Core.Connector;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.ClientConfiguration;

public sealed class ClientConfigurationService : IClientConfigurationService
{
    private readonly AnexClientOptions _options;
    private readonly IConnectorHost _connector;
    private readonly ILogger<ClientConfigurationService> _logger;

    public ClientConfigurationService(
        AnexClientOptions options,
        IConnectorHost connector,
        ILogger<ClientConfigurationService>? logger = null)
    {
        _options = options;
        _connector = connector;
        _logger = logger ?? NullLogger<ClientConfigurationService>.Instance;
    }

    public Task<ClientConfigurationResult> ConfigureCopilotAsync(
        string model = "company-default",
        bool useLocalConnector = false,
        CancellationToken cancellationToken = default)
    {
        var endpoint = useLocalConnector
            ? $"{ConnectorBaseUrl()}/v1"
            : _options.GatewayBaseUri.AbsoluteUri.TrimEnd('/') + "/v1";
        var instructions = OperatingSystem.IsWindows()
            ? string.Join(
                Environment.NewLine,
                "$env:COPILOT_PROVIDER_TYPE = \"openai\"",
                $"$env:COPILOT_PROVIDER_BASE_URL = \"{endpoint}\"",
                "$env:COPILOT_PROVIDER_WIRE_API = \"completions\"",
                $"$env:COPILOT_MODEL = \"{model}\"",
                "$env:COPILOT_PROVIDER_API_KEY_COMMAND = \"anex token --print\"",
                "copilot")
            : string.Join(
                Environment.NewLine,
                "export COPILOT_PROVIDER_TYPE=openai",
                $"export COPILOT_PROVIDER_BASE_URL=\"{endpoint}\"",
                "export COPILOT_PROVIDER_WIRE_API=completions",
                $"export COPILOT_MODEL=\"{model}\"",
                "export COPILOT_PROVIDER_API_KEY_COMMAND=\"anex token --print\"",
                "copilot");
        return Task.FromResult(new ClientConfigurationResult
        {
            Target = "GitHub Copilot CLI",
            Endpoint = endpoint,
            Instructions = instructions,
            Model = model,
            UsesLocalConnector = useLocalConnector
        });
    }

    public async Task<ClientConfigurationResult> ConfigureZCodeAsync(
        string model = "company-default",
        CancellationToken cancellationToken = default)
    {
        var path = Environment.GetEnvironmentVariable("ANEX_ZCODE_CONFIG")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".zcode", "v2", "provider_config.json");
        var fullPath = Path.GetFullPath(path);
        var connectorKey = ConnectorCredential();
        var endpoint = ConnectorBaseUrl() + "/v1";
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var root = await ReadObjectAsync(fullPath, cancellationToken);
        var providers = root["providers"] as JsonArray ?? new JsonArray();
        providers.RemoveAll(node => node is JsonObject obj && string.Equals(obj["id"]?.GetValue<string>(), "anex", StringComparison.Ordinal));
        providers.Add(new JsonObject
        {
            ["id"] = "anex",
            ["name"] = "Anex",
            ["type"] = "openai",
            ["baseUrl"] = endpoint,
            ["apiKey"] = connectorKey,
            ["headers"] = new JsonObject
            {
                [ConnectorEndpointHandler.ConnectorKeyHeader] = connectorKey
            },
            ["models"] = new JsonArray(model)
        });
        root["providers"] = providers;
        var temporary = fullPath + ".pending";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, root, new JsonSerializerOptions { WriteIndented = true }, cancellationToken);
        }

        File.Move(temporary, fullPath, overwrite: true);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(fullPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        _logger.LogInformation("Configured ZCode to use the Anex loopback connector.");
        return new ClientConfigurationResult
        {
            Target = "ZCode",
            Endpoint = endpoint,
            Instructions = "Open ZCode model settings, select Anex, and use the configured logical model. The per-session connector credential is stored in the local provider configuration; rerun 'anex connect zcode' after restarting the connector.",
            ConfigFilePath = fullPath,
            Model = model,
            UsesLocalConnector = true
        };
    }

    public Task<ClientConfigurationResult> ConfigureIdeAsync(
        string model = "company-default",
        CancellationToken cancellationToken = default)
    {
        var endpoint = _options.GatewayBaseUri.AbsoluteUri.TrimEnd('/') + "/v1";
        var instructions = JsonSerializer.Serialize(new
        {
            provider = "openai-compatible",
            baseUrl = endpoint,
            model,
            authentication = "exec-anex-token-print",
            command = "anex token --print"
        }, new JsonSerializerOptions { WriteIndented = true });
        return Task.FromResult(new ClientConfigurationResult
        {
            Target = "IDE plugin",
            Endpoint = endpoint,
            Instructions = instructions,
            Model = model,
            UsesLocalConnector = false
        });
    }

    private string ConnectorBaseUrl()
    {
        var status = _connector.Status;
        if (!status.IsRunning || status.Address is null)
        {
            throw new InvalidOperationException("Start the Anex local connector before configuring a proxy client.");
        }

        return status.Address.AbsoluteUri.TrimEnd('/');
    }

    private string ConnectorCredential()
    {
        var status = _connector.Status;
        if (!status.IsRunning || !status.HasConnectorKey)
        {
            throw new InvalidOperationException("The running Anex connector does not expose a per-session credential.");
        }

        return status.ConnectorKey!;
    }

    private static async Task<JsonObject> ReadObjectAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return new JsonObject();
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<JsonObject>(stream, cancellationToken: cancellationToken) ?? new JsonObject();
    }
}
