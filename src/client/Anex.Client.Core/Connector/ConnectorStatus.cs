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

namespace Anex.Client.Core.Connector;

public sealed record ConnectorStatus(bool IsRunning, Uri? Address, int Port, string? ConnectorKey = null)
{
    public static ConnectorStatus Stopped { get; } = new(false, null, 0, null);

    public bool HasConnectorKey => !string.IsNullOrWhiteSpace(ConnectorKey);

    public override string ToString() =>
        $"IsRunning={IsRunning}, Address={Address}, Port={Port}, ConnectorKey=[redacted]";
}
