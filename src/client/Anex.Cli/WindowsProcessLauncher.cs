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
using System.Text;

namespace Anex.Cli;

internal static class WindowsProcessLauncher
{
    private const uint CreateSuspended = 0x00000004;
    private const uint CreateNewProcessGroup = 0x00000200;
    private const uint CreateUnicodeEnvironment = 0x00000400;
    private const uint CreateNoWindow = 0x08000000;
    private const uint ResumeFailed = 0xFFFFFFFF;

    public static Process Start(ProcessStartInfo startInfo, IntPtr job)
    {
        if (startInfo.RedirectStandardInput || startInfo.RedirectStandardOutput || startInfo.RedirectStandardError)
        {
            throw new NotSupportedException("The Copilot process launcher does not redirect standard streams.");
        }

        var environment = string.Join('\0', startInfo.Environment
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Select(item => $"{item.Key}={item.Value}")) + "\0\0";
        var environmentPointer = Marshal.StringToHGlobalUni(environment);
        ProcessInformation information = default;
        Process? process = null;
        try
        {
            var startupInfo = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
            var flags = CreateSuspended | CreateNewProcessGroup | CreateUnicodeEnvironment;
            if (startInfo.CreateNoWindow)
            {
                flags |= CreateNoWindow;
            }

            if (!CreateProcess(startInfo.FileName, new StringBuilder(BuildCommandLine(startInfo)), IntPtr.Zero,
                    IntPtr.Zero, false, flags, environmentPointer,
                    string.IsNullOrWhiteSpace(startInfo.WorkingDirectory) ? null : startInfo.WorkingDirectory,
                    ref startupInfo, out information))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            process = Process.GetProcessById((int)information.ProcessId);
            _ = process.Handle;
            if (!AssignProcessToJobObject(job, information.Process))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            if (ResumeThread(information.Thread) == ResumeFailed)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            return process;
        }
        catch
        {
            if (information.Process != IntPtr.Zero)
            {
                TerminateProcess(information.Process, 1);
            }

            process?.Dispose();
            throw;
        }
        finally
        {
            if (information.Thread != IntPtr.Zero)
            {
                CloseHandle(information.Thread);
            }

            if (information.Process != IntPtr.Zero)
            {
                CloseHandle(information.Process);
            }

            Marshal.FreeHGlobal(environmentPointer);
        }
    }

    private static string BuildCommandLine(ProcessStartInfo startInfo)
    {
        var command = new StringBuilder(Quote(startInfo.FileName));
        foreach (var argument in startInfo.ArgumentList)
        {
            command.Append(' ').Append(Quote(argument));
        }

        if (!string.IsNullOrWhiteSpace(startInfo.Arguments))
        {
            command.Append(' ').Append(startInfo.Arguments);
        }

        return command.ToString();
    }

    private static string Quote(string argument)
    {
        if (argument.Length > 0 && !argument.Any(character => char.IsWhiteSpace(character) || character == '"'))
        {
            return argument;
        }

        var quoted = new StringBuilder("\"");
        var backslashes = 0;
        foreach (var character in argument)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            if (character == '"')
            {
                quoted.Append('\\', (backslashes * 2) + 1).Append('"');
                backslashes = 0;
                continue;
            }

            quoted.Append('\\', backslashes).Append(character);
            backslashes = 0;
        }

        quoted.Append('\\', backslashes * 2).Append('"');
        return quoted.ToString();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string? Reserved;
        public string? Desktop;
        public string? Title;
        public uint X;
        public uint Y;
        public uint XSize;
        public uint YSize;
        public uint XCountChars;
        public uint YCountChars;
        public uint FillAttribute;
        public uint Flags;
        public short ShowWindow;
        public short ReservedSize;
        public IntPtr ReservedPointer;
        public IntPtr StandardInput;
        public IntPtr StandardOutput;
        public IntPtr StandardError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr Process;
        public IntPtr Thread;
        public uint ProcessId;
        public uint ThreadId;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateProcess(string applicationName, StringBuilder commandLine,
        IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags,
        IntPtr environment, string? currentDirectory, ref StartupInfo startupInfo,
        out ProcessInformation processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint ResumeThread(IntPtr thread);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateProcess(IntPtr process, uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
