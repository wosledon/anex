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

namespace Anex.Client.Core.ClientConfiguration;

public interface IClientConfigurationService
{
    Task<ClientConfigurationResult> ConfigureCopilotAsync(
        string model = "company-default",
        bool useLocalConnector = false,
        CancellationToken cancellationToken = default);

    Task<ClientConfigurationResult> ConfigureZCodeAsync(
        string model = "company-default",
        CancellationToken cancellationToken = default);

    Task<ClientConfigurationResult> ConfigureIdeAsync(
        string model = "company-default",
        CancellationToken cancellationToken = default);
}
