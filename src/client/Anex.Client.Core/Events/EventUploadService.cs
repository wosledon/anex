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

using Anex.Client.Core.Api;
using Anex.Contracts.Telemetry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Events;

public sealed class EventUploadService : IEventUploadService
{
    private readonly EventQueueStore _queue;
    private readonly IAnexApiClient _apiClient;
    private readonly int _batchSize;
    private readonly SemaphoreSlim _flushSync = new(1, 1);
    private readonly ILogger<EventUploadService> _logger;

    public EventUploadService(
        EventQueueStore queue,
        IAnexApiClient apiClient,
        int batchSize = 50,
        ILogger<EventUploadService>? logger = null)
    {
        _queue = queue;
        _apiClient = apiClient;
        _batchSize = Math.Clamp(batchSize, 1, 500);
        _logger = logger ?? NullLogger<EventUploadService>.Instance;
    }

    public int PendingCount => _queue.PendingCount;

    public Task EnqueueAsync(EventEnvelope value, CancellationToken cancellationToken = default) =>
        _queue.EnqueueAsync(value, cancellationToken);

    public async Task<int> FlushAsync(CancellationToken cancellationToken = default)
    {
        await _flushSync.WaitAsync(cancellationToken);
        var uploaded = 0;
        try
        {
            while (true)
            {
                var batch = await _queue.TakeBatchAsync(_batchSize, cancellationToken);
                if (batch.Count == 0)
                {
                    break;
                }

                var response = await _apiClient.UploadEventsAsync(
                    new EventBatchUploadRequest(batch.Select(item => item.Value).ToArray()),
                    cancellationToken);
                if (response is null)
                {
                    await _queue.RemoveAsync(batch, cancellationToken);
                    uploaded += batch.Count;
                    continue;
                }

                var successfulIds = response.Results
                    .Where(result => result.Accepted || result.Duplicate)
                    .Select(result => result.EventId)
                    .ToHashSet(StringComparer.Ordinal);
                var successful = batch.Where(item => successfulIds.Contains(item.Value.EventId)).ToArray();
                await _queue.RemoveAsync(successful, cancellationToken);
                uploaded += successful.Length;
                if (successful.Length == 0)
                {
                    throw new ApiException(502, "Anex rejected every event in the batch.");
                }
            }

            _logger.LogInformation("Uploaded {EventCount} Anex usage events.", uploaded);
            return uploaded;
        }
        catch (Exception exception) when (exception is ApiException or HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            _logger.LogWarning(exception, "Anex event upload failed. {PendingCount} events remain queued for retry.", PendingCount);
            throw;
        }
        finally
        {
            _flushSync.Release();
        }
    }
}
