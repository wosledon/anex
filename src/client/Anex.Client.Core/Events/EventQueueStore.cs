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

using System.Security.Cryptography;
using System.Text.Json;
using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;

namespace Anex.Client.Core.Events;

public sealed class EventQueueStore
{
    private readonly string _directory;
    private readonly IEventProtector _protector;
    private readonly SemaphoreSlim _sync = new(1, 1);

    public EventQueueStore(string directory, IEventProtector protector)
    {
        _directory = Path.GetFullPath(directory);
        _protector = protector;
        Directory.CreateDirectory(_directory);
    }

    public async Task EnqueueAsync(EventEnvelope value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (string.IsNullOrWhiteSpace(value.EventId))
        {
            throw new ArgumentException("An event must contain a non-empty event_id.", nameof(value));
        }

        var plaintext = JsonSerializer.Serialize(value, ContractJson.DefaultOptions);
        var protectedText = _protector.Protect(plaintext);
        await _sync.WaitAsync(cancellationToken);
        try
        {
            var id = Guid.NewGuid().ToString("N");
            var pending = Path.Combine(_directory, $".{id}.pending");
            var destination = Path.Combine(_directory, $"{id}.evt");
            await File.WriteAllTextAsync(pending, protectedText, cancellationToken);
            File.Move(pending, destination);
        }
        finally
        {
            _sync.Release();
        }
    }

    public async Task<IReadOnlyList<QueueItem>> TakeBatchAsync(int maxCount, CancellationToken cancellationToken = default)
    {
        await _sync.WaitAsync(cancellationToken);
        try
        {
            var items = new List<QueueItem>();
            foreach (var path in Directory.EnumerateFiles(_directory, "*.evt").OrderBy(file => file).Take(maxCount))
            {
                try
                {
                    var plaintext = _protector.Unprotect(await File.ReadAllTextAsync(path, cancellationToken));
                    var value = JsonSerializer.Deserialize<EventEnvelope>(plaintext, ContractJson.DefaultOptions)
                        ?? throw new JsonException("The event payload was empty.");
                    items.Add(new QueueItem(path, value));
                }
                catch (Exception exception) when (exception is CryptographicException or JsonException or IOException)
                {
                    File.Move(path, path + ".invalid", overwrite: true);
                }
            }

            return items;
        }
        finally
        {
            _sync.Release();
        }
    }

    public async Task RemoveAsync(IEnumerable<QueueItem> items, CancellationToken cancellationToken = default)
    {
        await _sync.WaitAsync(cancellationToken);
        try
        {
            foreach (var item in items)
            {
                File.Delete(item.Path);
            }
        }
        finally
        {
            _sync.Release();
        }
    }

    public int PendingCount
    {
        get
        {
            try
            {
                return Directory.EnumerateFiles(_directory, "*.evt").Count();
            }
            catch (DirectoryNotFoundException)
            {
                return 0;
            }
        }
    }
}

public sealed record QueueItem(string Path, EventEnvelope Value);
