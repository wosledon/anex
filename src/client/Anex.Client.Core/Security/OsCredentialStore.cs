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
using System.Runtime.InteropServices;
using System.Text;
using Anex.Contracts.Common;

namespace Anex.Client.Core.Security;

public sealed class OsCredentialStore : ISecureCredentialStore
{
    private const string AccountName = "anex-refresh-token";
    private const string SecurityLibrary = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundationLibrary = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const int ErrSecSuccess = 0;
    private const int ErrSecItemNotFound = -25300;
    private const int ErrSecDuplicateItem = -25299;
    private const uint Utf8Encoding = 0x08000100;
    private const string ClassKey = "class";
    private const string GenericPasswordClass = "genp";
    private const string ServiceKey = "svce";
    private const string AccountKey = "acct";
    private const string ValueDataKey = "v_Data";
    private const string ReturnDataKey = "r_Data";
    private const string MatchLimitKey = "m_Limit";
    private const string MatchLimitOne = "One";

    public Task<StoredCredential?> GetAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        ValidateServiceName(serviceName);
        if (OperatingSystem.IsWindows())
        {
            return Task.FromResult(WindowsGet(serviceName));
        }

        if (OperatingSystem.IsMacOS())
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(MacOsGet(serviceName, cancellationToken));
        }

        if (OperatingSystem.IsLinux())
        {
            return RunLinuxAsync("lookup", serviceName, read: true, input: null, cancellationToken);
        }

        throw new PlatformNotSupportedException("The operating system credential manager is not supported on this platform.");
    }

    public Task SetAsync(string serviceName, StoredCredential credential, CancellationToken cancellationToken = default)
    {
        ValidateServiceName(serviceName);
        ArgumentNullException.ThrowIfNull(credential);
        var json = System.Text.Json.JsonSerializer.Serialize(credential, ContractJson.DefaultOptions);

        if (OperatingSystem.IsWindows())
        {
            WindowsSet(serviceName, json);
            return Task.CompletedTask;
        }

        if (OperatingSystem.IsMacOS())
        {
            MacOsSet(serviceName, json, cancellationToken);
            return Task.CompletedTask;
        }

        if (OperatingSystem.IsLinux())
        {
            return RunLinuxAsync("store", serviceName, read: false, input: json, cancellationToken);
        }

        throw new PlatformNotSupportedException("The operating system credential manager is not supported on this platform.");
    }

    public Task DeleteAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        ValidateServiceName(serviceName);
        if (OperatingSystem.IsWindows())
        {
            WindowsDelete(serviceName);
            return Task.CompletedTask;
        }

        if (OperatingSystem.IsMacOS())
        {
            MacOsDelete(serviceName, cancellationToken);
            return Task.CompletedTask;
        }

        if (OperatingSystem.IsLinux())
        {
            return RunLinuxAsync("clear", serviceName, read: false, input: null, cancellationToken);
        }

        throw new PlatformNotSupportedException("The operating system credential manager is not supported on this platform.");
    }

    private async Task<StoredCredential?> RunLinuxAsync(
        string command,
        string serviceName,
        bool read,
        string? input,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo("secret-tool")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = !read,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add(command);
        if (command == "store")
        {
            startInfo.ArgumentList.Add("--label=Anex");
        }

        startInfo.ArgumentList.Add("service");
        startInfo.ArgumentList.Add(serviceName);
        return await RunAsync(startInfo, input, read, cancellationToken);
    }

    private static async Task<StoredCredential?> RunAsync(
        ProcessStartInfo startInfo,
        string? input,
        bool read,
        CancellationToken cancellationToken)
    {
        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException("Unable to start the operating system credential manager.");
        }

        if (input is not null && process.StartInfo.RedirectStandardInput)
        {
            await process.StandardInput.WriteAsync(input.AsMemory(), cancellationToken);
            process.StandardInput.Close();
        }

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("The operating system credential manager did not respond.");
        }

        var output = (await outputTask).Trim();
        var error = (await errorTask).Trim();
        if (process.ExitCode != 0)
        {
            if (!read && error.Contains("not found", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            throw new InvalidOperationException("The operating system credential manager operation failed.");
        }

        if (!read || output.Length == 0)
        {
            return null;
        }

        return System.Text.Json.JsonSerializer.Deserialize<StoredCredential>(output, ContractJson.DefaultOptions);
    }

    // Native SecItem calls keep credential bytes out of process arguments and avoid the security CLI prompt length limit.
    private static StoredCredential? MacOsGet(string serviceName, CancellationToken cancellationToken)
    {
        var query = CreateMacOsQuery(serviceName, includeReturnData: true);
        try
        {
            var status = SecItemCopyMatching(query, out var result);
            if (status == ErrSecItemNotFound)
            {
                return null;
            }

            ThrowIfMacOsError(status, "read");
            if (result == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var length = checked((int)CFDataGetLength(result));
                if (length <= 0)
                {
                    return null;
                }

                var buffer = new byte[length];
                try
                {
                    Marshal.Copy(CFDataGetBytePtr(result), buffer, 0, length);
                    cancellationToken.ThrowIfCancellationRequested();
                    var json = Encoding.UTF8.GetString(buffer);
                    return System.Text.Json.JsonSerializer.Deserialize<StoredCredential>(json, ContractJson.DefaultOptions);
                }
                finally
                {
                    Array.Clear(buffer, 0, buffer.Length);
                }
            }
            finally
            {
                CFRelease(result);
            }
        }
        finally
        {
            CFRelease(query);
        }
    }

    private static void MacOsSet(string serviceName, string json, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var passwordBytes = Encoding.UTF8.GetBytes(json);
        var query = CreateMacOsQuery(serviceName, includeReturnData: false);
        var attributes = CreateMacOsDictionary((ValueDataKey, CreateMacOsData(passwordBytes), true));
        var addAttributes = IntPtr.Zero;
        try
        {
            var status = SecItemUpdate(query, attributes);
            if (status == ErrSecItemNotFound)
            {
                addAttributes = CreateMacOsDictionary(
                    (ClassKey, CreateMacOsString(GenericPasswordClass), true),
                    (ServiceKey, CreateMacOsString(serviceName), true),
                    (AccountKey, CreateMacOsString(AccountName), true),
                    (ValueDataKey, CreateMacOsData(passwordBytes), true));
                status = SecItemAdd(addAttributes, out var addedItem);
                if (addedItem != IntPtr.Zero)
                {
                    CFRelease(addedItem);
                }

                if (status == ErrSecDuplicateItem)
                {
                    status = SecItemUpdate(query, attributes);
                }
            }

            ThrowIfMacOsError(status, "write");
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            Array.Clear(passwordBytes, 0, passwordBytes.Length);
            if (addAttributes != IntPtr.Zero)
            {
                CFRelease(addAttributes);
            }

            CFRelease(attributes);
            CFRelease(query);
        }
    }

    private static void MacOsDelete(string serviceName, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var query = CreateMacOsQuery(serviceName, includeReturnData: false);
        try
        {
            var status = SecItemDelete(query);
            if (status != ErrSecSuccess && status != ErrSecItemNotFound)
            {
                ThrowIfMacOsError(status, "delete");
            }

            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            CFRelease(query);
        }
    }

    private static IntPtr CreateMacOsQuery(string serviceName, bool includeReturnData)
    {
        var entries = new List<(string Key, IntPtr Value, bool ReleaseValue)>
        {
            (ClassKey, CreateMacOsString(GenericPasswordClass), true),
            (ServiceKey, CreateMacOsString(serviceName), true),
            (AccountKey, CreateMacOsString(AccountName), true)
        };
        if (includeReturnData)
        {
            entries.Add((ReturnDataKey, CFBooleanGetTrue(), false));
            entries.Add((MatchLimitKey, CreateMacOsString(MatchLimitOne), true));
        }

        return CreateMacOsDictionary(entries.ToArray());
    }

    private static IntPtr CreateMacOsDictionary(params (string Key, IntPtr Value, bool ReleaseValue)[] entries)
    {
        var keys = new IntPtr[entries.Length];
        var values = new IntPtr[entries.Length];
        var keyObjects = new IntPtr[entries.Length];
        try
        {
            for (var index = 0; index < entries.Length; index++)
            {
                keyObjects[index] = CreateMacOsString(entries[index].Key);
                keys[index] = keyObjects[index];
                values[index] = entries[index].Value;
            }

            var dictionary = CfDictionaryCreate(IntPtr.Zero, keys, values, entries.Length, IntPtr.Zero, IntPtr.Zero);
            if (dictionary == IntPtr.Zero)
            {
                throw new InvalidOperationException("Unable to create a macOS Keychain query.");
            }

            for (var index = 0; index < entries.Length; index++)
            {
                if (entries[index].ReleaseValue)
                {
                    CFRelease(entries[index].Value);
                }
            }

            return dictionary;
        }
        catch
        {
            for (var index = 0; index < entries.Length; index++)
            {
                if (entries[index].ReleaseValue)
                {
                    CFRelease(entries[index].Value);
                }
            }

            throw;
        }
        finally
        {
            foreach (var keyObject in keyObjects)
            {
                if (keyObject != IntPtr.Zero)
                {
                    CFRelease(keyObject);
                }
            }
        }
    }

    private static IntPtr CreateMacOsString(string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        return CfStringCreateWithBytes(IntPtr.Zero, bytes, bytes.Length, Utf8Encoding, 0);
    }

    private static IntPtr CreateMacOsData(byte[] value) =>
        CfDataCreate(IntPtr.Zero, value, value.Length);

    private static void ThrowIfMacOsError(int status, string operation)
    {
        if (status == ErrSecSuccess)
        {
            return;
        }

        throw new InvalidOperationException($"The macOS Keychain could not {operation} the Anex credential ({status}).");
    }

    private static void WindowsSet(string serviceName, string json)
    {
        var blob = Marshal.StringToHGlobalUni(json);
        try
        {
            var credential = new Credential
            {
                Type = 1,
                TargetName = serviceName,
                UserName = AccountName,
                CredentialBlob = blob,
                CredentialBlobSize = (uint)((json.Length + 1) * sizeof(char)),
                Persist = 2,
                Comment = "Anex rotating refresh credential"
            };
            if (!CredWrite(ref credential, 0))
            {
                throw new InvalidOperationException("Unable to write the Anex credential to Windows Credential Manager.");
            }
        }
        finally
        {
            Marshal.FreeHGlobal(blob);
        }
    }

    private static StoredCredential? WindowsGet(string serviceName)
    {
        if (!CredRead(serviceName, 1, 0, out var pointer) || pointer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var credential = Marshal.PtrToStructure<Credential>(pointer);
            if (credential.CredentialBlob == IntPtr.Zero || credential.CredentialBlobSize == 0)
            {
                return null;
            }

            var json = Marshal.PtrToStringUni(credential.CredentialBlob, (int)(credential.CredentialBlobSize / sizeof(char)))!;
            return System.Text.Json.JsonSerializer.Deserialize<StoredCredential>(json.TrimEnd('\0'), ContractJson.DefaultOptions);
        }
        finally
        {
            CredFree(pointer);
        }
    }

    private static void WindowsDelete(string serviceName)
    {
        if (!CredDelete(serviceName, 1, 0))
        {
            var error = Marshal.GetLastWin32Error();
            if (error != 1168)
            {
                throw new InvalidOperationException("Unable to delete the Anex credential from Windows Credential Manager.");
            }
        }
    }

    private static void ValidateServiceName(string serviceName)
    {
        if (string.IsNullOrWhiteSpace(serviceName))
        {
            throw new ArgumentException("A credential service name is required.", nameof(serviceName));
        }
    }

    [DllImport(SecurityLibrary)]
    private static extern int SecItemCopyMatching(IntPtr query, out IntPtr result);

    [DllImport(SecurityLibrary)]
    private static extern int SecItemUpdate(IntPtr query, IntPtr attributes);

    [DllImport(SecurityLibrary)]
    private static extern int SecItemAdd(IntPtr attributes, out IntPtr result);

    [DllImport(SecurityLibrary)]
    private static extern int SecItemDelete(IntPtr query);

    [DllImport(CoreFoundationLibrary)]
    private static extern IntPtr CFBooleanGetTrue();

    [DllImport(CoreFoundationLibrary)]
    private static extern void CFRelease(IntPtr value);

    [DllImport(CoreFoundationLibrary)]
    private static extern IntPtr CfStringCreateWithBytes(IntPtr allocator, byte[] chars, nint numBytes, uint encoding, byte isExternalStorage);

    [DllImport(CoreFoundationLibrary)]
    private static extern IntPtr CfDataCreate(IntPtr allocator, byte[] bytes, nint length);

    [DllImport(CoreFoundationLibrary)]
    private static extern nint CFDataGetLength(IntPtr data);

    [DllImport(CoreFoundationLibrary)]
    private static extern IntPtr CFDataGetBytePtr(IntPtr data);

    [DllImport(CoreFoundationLibrary)]
    private static extern IntPtr CfDictionaryCreate(IntPtr allocator, IntPtr[] keys, IntPtr[] values, nint numValues, IntPtr keyCallBacks, IntPtr valueCallBacks);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Credential
    {
        public uint Flags;
        public uint Type;
        public string TargetName;
        public string Comment;
        public SystemTime LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public uint Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string TargetAlias;
        public string UserName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemTime
    {
        public ushort Year;
        public ushort Month;
        public ushort DayOfWeek;
        public ushort Day;
        public ushort Hour;
        public ushort Minute;
        public ushort Second;
        public ushort Milliseconds;
    }

    [DllImport("advapi32.dll", EntryPoint = "CredWriteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredWrite(ref Credential credential, uint flags);

    [DllImport("advapi32.dll", EntryPoint = "CredReadW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredRead(string target, uint type, uint flags, out IntPtr credential);

    [DllImport("advapi32.dll", EntryPoint = "CredDeleteW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CredDelete(string target, uint type, uint flags);

    [DllImport("advapi32.dll")]
    private static extern void CredFree(IntPtr credential);
}
