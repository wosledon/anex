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
    private readonly ConcurrentDictionary<string, object> _previews = new();

    public void Set(string id, object value) => _previews[id] = value;

    public T? Get<T>(string id) =>
        _previews.TryGetValue(id, out var value) && value is T typed ? typed : default;
}
