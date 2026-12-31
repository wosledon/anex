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
// Modified to stop automatic models.dev catalog sync (2026-12-23).
// Modified to expire and atomically consume migration previews (2026-12-31).

using System.Collections.Concurrent;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Common;

public interface IJobEnqueuer
{
    Task EnqueueOrganizationSyncAsync(Guid runId);
    Task EnqueueHealthChecksAsync();
    Task EnqueueRetentionCleanupAsync();
    Task EnqueueAlertEscalationAsync();
}

public sealed class PreviewStore
{
    private readonly ConcurrentDictionary<string, (object Value, DateTimeOffset ExpiresAt)> _previews = new();
    private readonly ConcurrentQueue<(string Id, DateTimeOffset ExpiresAt)> _expirations = new();

    public void Set(string id, object value, DateTimeOffset expiresAt)
    {
        var now = DateTimeOffset.UtcNow;
        while (_expirations.TryPeek(out var next) && next.ExpiresAt <= now)
        {
            if (_expirations.TryDequeue(out var expired) && _previews.TryGetValue(expired.Id, out var entry) &&
                entry.ExpiresAt == expired.ExpiresAt)
            {
                _previews.TryRemove(new KeyValuePair<string, (object, DateTimeOffset)>(expired.Id, entry));
            }
        }

        _previews[id] = (value, expiresAt);
        _expirations.Enqueue((id, expiresAt));
    }

    public T? Get<T>(string id) =>
        _previews.TryGetValue(id, out var entry) && entry.Value is T typed ? typed : default;

    public T? Take<T>(string id, Func<T, bool> matches) where T : class
    {
        if (!_previews.TryGetValue(id, out var entry) || entry.Value is not T typed || !matches(typed))
        {
            return null;
        }

        return _previews.TryRemove(new KeyValuePair<string, (object, DateTimeOffset)>(id, entry)) ? typed : null;
    }
}
