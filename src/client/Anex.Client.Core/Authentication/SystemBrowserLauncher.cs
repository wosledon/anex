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

using System.Diagnostics;

namespace Anex.Client.Core.Authentication;

public sealed class SystemBrowserLauncher : IBrowserLauncher
{
    public Task OpenAsync(Uri uri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(uri);
        var startInfo = new ProcessStartInfo
        {
            UseShellExecute = true,
            CreateNoWindow = true
        };

        if (OperatingSystem.IsWindows())
        {
            startInfo.FileName = uri.AbsoluteUri;
        }
        else if (OperatingSystem.IsMacOS())
        {
            startInfo.FileName = "/usr/bin/open";
            startInfo.UseShellExecute = false;
            startInfo.ArgumentList.Add(uri.AbsoluteUri);
        }
        else if (OperatingSystem.IsLinux())
        {
            startInfo.FileName = "xdg-open";
            startInfo.UseShellExecute = false;
            startInfo.ArgumentList.Add(uri.AbsoluteUri);
        }
        else
        {
            throw new PlatformNotSupportedException("Opening a system browser is not supported on this platform.");
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Unable to open the system browser.");
        return Task.CompletedTask;
    }
}
