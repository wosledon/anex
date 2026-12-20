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
// Modified: added shared client-core composition, single-instance enforcement, and DryIoc startup.

using Anex.Client.Core;
using Anex.Client.Core.Configuration;
using Anex.Contracts.Auth;
using Anex.Desktop.Services;
using Avalonia;
using DryIoc;

namespace Anex.Desktop;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        using var instanceGuard = SingleInstanceGuard.TryAcquire();
        if (!instanceGuard.IsPrimary)
        {
            return 0;
        }

        var configured = AnexClientConfigurationLoader.Load();
        var options = configured with { ClientType = ClientType.AnexDesktop };
        var client = AnexClientServices.Create(options);
        using var container = DesktopServices.Build(client);
        App.Services = container;
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
        App.Services = null;
        await client.DisposeAsync();
        return 0;
    }
}
