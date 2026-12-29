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

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Anex.Cli;

internal sealed class CopilotProcessLifecycle : IDisposable
{
    private const int SigKill = 9;
    private const int NoSuchProcess = 3;
    private const uint JobObjectLimitKillOnJobClose = 0x2000;
    private readonly Process _process;
    private IntPtr _jobHandle;

    private CopilotProcessLifecycle(Process process, IntPtr jobHandle)
    {
        _process = process;
        _jobHandle = jobHandle;
    }

    public int ExitCode => _process.ExitCode;

    public bool HasExited => _process.HasExited;

    public static CopilotProcessLifecycle Start(ProcessStartInfo startInfo)
    {
        Process? process = null;
        var jobHandle = IntPtr.Zero;
        var started = false;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                jobHandle = CreateWindowsJob();
                process = WindowsProcessLauncher.Start(startInfo, jobHandle);
                started = true;
            }
            else
            {
                ConfigureProcessGroup(startInfo);
                process = new Process { StartInfo = startInfo };
                if (!process.Start())
                {
                    throw new InvalidOperationException("Unable to launch Copilot CLI.");
                }

                started = true;
            }

            return new CopilotProcessLifecycle(process, jobHandle);
        }
        catch
        {
            if (jobHandle != IntPtr.Zero)
            {
                CloseHandle(jobHandle);
            }

            if (started && process is not null && !process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            process?.Dispose();
            throw;
        }
    }

    public async Task<bool> WaitForExitAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch
        {
            await TerminateAsync();
            throw;
        }

        await TerminateAsync();
        return !cancellationToken.IsCancellationRequested;
    }

    public void Dispose()
    {
        CloseWindowsJob();
        _process.Dispose();
    }

    private static void ConfigureProcessGroup(ProcessStartInfo startInfo)
    {
        if (OperatingSystem.IsLinux())
        {
            PrependLauncher(startInfo, "setsid");
        }
        else if (OperatingSystem.IsMacOS())
        {
            PrependLauncher(startInfo, "/usr/bin/perl", "-e",
                "use POSIX qw(setsid); setsid() >= 0 or die \"Unable to create a process group\"; " +
                "exec { $ARGV[0] } @ARGV or die \"Unable to launch Copilot CLI: $!\\n\";");
        }
    }

    private static void PrependLauncher(ProcessStartInfo startInfo, string launcher, params string[] launcherArguments)
    {
        if (!string.IsNullOrEmpty(startInfo.Arguments))
        {
            throw new ArgumentException("Copilot process arguments must use ArgumentList.", nameof(startInfo));
        }

        var executable = startInfo.FileName;
        var arguments = startInfo.ArgumentList.ToArray();
        startInfo.FileName = launcher;
        startInfo.ArgumentList.Clear();
        foreach (var argument in launcherArguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.ArgumentList.Add(executable);
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
    }

    public async Task TerminateAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            CloseWindowsJob();
        }
        else if (Kill(-_process.Id, SigKill) != 0 && Marshal.GetLastPInvokeError() != NoSuchProcess)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        await _process.WaitForExitAsync(CancellationToken.None);
    }

    private static IntPtr CreateWindowsJob()
    {
        var job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        try
        {
            var limits = new JobObjectExtendedLimitInformation
            {
                BasicLimitInformation = new JobObjectBasicLimitInformation
                {
                    LimitFlags = JobObjectLimitKillOnJobClose,
                },
            };
            if (!SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf<JobObjectExtendedLimitInformation>()))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return job;
        }
        catch
        {
            CloseHandle(job);
            throw;
        }
    }

    private void CloseWindowsJob()
    {
        if (_jobHandle == IntPtr.Zero)
        {
            return;
        }

        if (!CloseHandle(_jobHandle))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        _jobHandle = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount;
        public ulong WriteOperationCount;
        public ulong OtherOperationCount;
        public ulong ReadTransferCount;
        public ulong WriteTransferCount;
        public ulong OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateJobObject(IntPtr jobAttributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int informationClass,
        ref JobObjectExtendedLimitInformation information, uint informationLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static extern int Kill(int processId, int signal);
}
