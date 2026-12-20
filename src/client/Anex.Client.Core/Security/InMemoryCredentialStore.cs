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

using System.Collections.Concurrent;

namespace Anex.Client.Core.Security;

public sealed class InMemoryCredentialStore : ISecureCredentialStore
{
    private readonly ConcurrentDictionary<string, StoredCredential> _credentials = new(StringComparer.Ordinal);

    public Task<StoredCredential?> GetAsync(string serviceName, CancellationToken cancellationToken = default) =>
        Task.FromResult(_credentials.TryGetValue(serviceName, out var credential) ? credential : null);

    public Task SetAsync(string serviceName, StoredCredential credential, CancellationToken cancellationToken = default)
    {
        _credentials[serviceName] = credential;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(string serviceName, CancellationToken cancellationToken = default)
    {
        _credentials.TryRemove(serviceName, out _);
        return Task.CompletedTask;
    }
}
