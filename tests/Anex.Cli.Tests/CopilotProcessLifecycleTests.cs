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

using System.Diagnostics;

namespace Anex.Cli.Tests;

public sealed class CopilotProcessLifecycleTests
{
    [Fact]
    public async Task CancellationTerminatesTheChildProcessTree()
    {
        using var process = CopilotProcessLifecycle.Start(StartShell("sleep 30", "ping -t 127.0.0.1 > nul"));
        using var cancellation = new CancellationTokenSource();
        try
        {
            var wait = process.WaitForExitAsync(cancellation.Token);
            cancellation.Cancel();

            Assert.False(await wait.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.True(process.HasExited);
        }
        finally
        {
            if (!process.HasExited)
            {
                await process.TerminateAsync();
            }
        }
    }

    [Fact]
    public async Task NaturalExitPreservesTheChildExitCode()
    {
        using var process = CopilotProcessLifecycle.Start(StartShell("exit 7", "exit 7"));

        Assert.True(await process.WaitForExitAsync(CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(7, process.ExitCode);
    }

    [Fact]
    public async Task CancellationAfterNaturalExitIsNotReportedAsSuccess()
    {
        using var process = CopilotProcessLifecycle.Start(StartShell("exit 0", "exit 0"));
        Assert.True(await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.False(await process.WaitForExitAsync(cancellation.Token).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task ParentExitDoesNotLeaveGrandchildrenRunning()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var pidFile = Path.GetTempFileName();
        int? childId = null;
        try
        {
            var startInfo = StartShell("sleep 30 & child=$!; printf '%s' \"$child\" > \"$1\"", "exit 0");
            startInfo.ArgumentList.Add("anex-process-test");
            startInfo.ArgumentList.Add(pidFile);
            using var process = CopilotProcessLifecycle.Start(startInfo);

            Assert.True(await process.WaitForExitAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10)));
            childId = int.Parse(await File.ReadAllTextAsync(pidFile));
            Assert.True(await WaitForProcessExitAsync(childId.Value));
        }
        finally
        {
            if (childId is not null)
            {
                try
                {
                    using var child = Process.GetProcessById(childId.Value);
                    if (!child.HasExited)
                    {
                        child.Kill(entireProcessTree: true);
                    }
                }
                catch (ArgumentException)
                {
                    // The child exited before cleanup.
                }
            }

            File.Delete(pidFile);
        }
    }

    private static async Task<bool> WaitForProcessExitAsync(int processId)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                if (process.HasExited)
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    private static ProcessStartInfo StartShell(string unixCommand, string windowsCommand)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = OperatingSystem.IsWindows() ? "cmd.exe" : "/bin/sh",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };
        startInfo.ArgumentList.Add(OperatingSystem.IsWindows() ? "/c" : "-c");
        startInfo.ArgumentList.Add(OperatingSystem.IsWindows() ? windowsCommand : unixCommand);
        return startInfo;
    }
}
