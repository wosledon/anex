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

using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.ClientConfiguration;
using Anex.Client.Core.Configuration;
using Anex.Client.Core.Connector;
using Anex.Client.Core.Diagnostics;
using Anex.Client.Core.Events;
using Anex.Client.Core.Workspace;

namespace Anex.Client.Core;

public interface IAnexClient : IAsyncDisposable
{
    AnexClientOptions Options { get; }

    IAuthenticationService Authentication { get; }

    ITokenService Tokens { get; }

    IAnexApiClient Api { get; }

    IConnectorHost Connector { get; }

    IWorkspaceService Workspace { get; }

    IEventUploadService Events { get; }

    IClientConfigurationService ClientConfiguration { get; }

    IDoctorService Doctor { get; }
}
