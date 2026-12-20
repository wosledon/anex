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

using Anex.Client.Core.Configuration;

namespace Anex.Desktop.Services;

public sealed class SingleInstanceGuard : IDisposable
{
    private readonly FileStream? _lockFile;

    private SingleInstanceGuard(FileStream? lockFile)
    {
        _lockFile = lockFile;
        IsPrimary = lockFile is not null;
    }

    public bool IsPrimary { get; }

    public static SingleInstanceGuard TryAcquire()
    {
        var directory = AnexPaths.EnsureDirectory(AnexPaths.LocalDataDirectory);
        var path = Path.Combine(directory, "anex-desktop.instance");
        try
        {
            return new SingleInstanceGuard(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose));
        }
        catch (IOException)
        {
            return new SingleInstanceGuard(null);
        }
    }

    public void Dispose() => _lockFile?.Dispose();
}
