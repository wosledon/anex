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
using Anex.Client.Core.ClientConfiguration;
using Anex.Client.Core.Connector;

namespace Anex.Client.Core.Tests;

public sealed class ClientConfigurationServiceTests
{
    [Fact]
    public async Task ZCodeUsesPerSessionCredentialAndCopilotKeepsDirectBearerFlow()
    {
        const string connectorKey = "per-session-connector-credential";
        var connector = new FakeConnectorHost(new ConnectorStatus(true, new Uri("http://127.0.0.1:8787"), 8787, connectorKey));
        var service = new ClientConfigurationService(TestUtilities.Options(), connector);
        var directory = TestUtilities.ProjectTestDirectory("zcode");
        var configPath = Path.Combine(directory, "provider_config.json");
        var previous = Environment.GetEnvironmentVariable("ANEX_ZCODE_CONFIG");
        Environment.SetEnvironmentVariable("ANEX_ZCODE_CONFIG", configPath);
        try
        {
            var zcode = await service.ConfigureZCodeAsync("company-default");
            using var document = JsonDocument.Parse(await File.ReadAllTextAsync(configPath));
            var provider = document.RootElement.GetProperty("providers").EnumerateArray()
                .Single(value => value.GetProperty("id").GetString() == "anex");

            Assert.Equal(connectorKey, provider.GetProperty("apiKey").GetString());
            Assert.Equal(connectorKey, provider.GetProperty("headers").GetProperty(ConnectorEndpointHandler.ConnectorKeyHeader).GetString());
            Assert.DoesNotContain("anex-local", zcode.Instructions);
            Assert.DoesNotContain(connectorKey, zcode.Instructions);

            var copilot = await service.ConfigureCopilotAsync(useLocalConnector: false);
            Assert.Contains("anex token --print", copilot.Instructions);
            Assert.DoesNotContain(connectorKey, copilot.Instructions);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ANEX_ZCODE_CONFIG", previous);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private sealed class FakeConnectorHost : IConnectorHost
    {
        public FakeConnectorHost(ConnectorStatus status) => Status = status;

        public event EventHandler<ConnectorStatus>? StateChanged;

        public ConnectorStatus Status { get; }

        public void RaiseStateChanged() => StateChanged?.Invoke(this, Status);

        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
