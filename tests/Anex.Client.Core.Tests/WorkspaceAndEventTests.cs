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

using System.Text.Json;
using Anex.Client.Core.Api;
using Anex.Client.Core.Events;
using Anex.Client.Core.Workspace;
using Anex.Contracts.Auth;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;

namespace Anex.Client.Core.Tests;

public sealed class WorkspaceAndEventTests
{
    [Fact]
    public async Task WorkspaceInitializationDoesNotWriteFullLocalPath()
    {
        var directory = TestUtilities.ProjectTestDirectory("workspace");
        var tokens = new FakeTokenService();
        var service = new WorkspaceService(new UnusedApiClient(), tokens, ClientType.AnexCli);

        var workspace = await service.InitializeAsync(directory);
        var json = await File.ReadAllTextAsync(Path.Combine(directory, ".anex", "workspace.json"));

        Assert.StartsWith("ws_", workspace.WorkspaceId);
        Assert.NotNull(workspace.LocalPathHash);
        Assert.DoesNotContain(directory, json, StringComparison.OrdinalIgnoreCase);
        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public async Task EventQueueEncryptsAtRestAndRemovesOnlyAcceptedEvents()
    {
        var directory = TestUtilities.ProjectTestDirectory("events");
        var queue = new EventQueueStore(directory, new PlaintextProtector());
        var api = new RecordingApiClient();
        var service = new EventUploadService(queue, api, batchSize: 10);
        var accepted = CreateEvent("event-1");
        var rejected = CreateEvent("event-2");
        await service.EnqueueAsync(accepted);
        await service.EnqueueAsync(rejected);
        var protectedFiles = Directory.GetFiles(directory, "*.evt");
        Assert.Equal(2, protectedFiles.Length);
        foreach (var file in protectedFiles)
        {
            var protectedText = await File.ReadAllTextAsync(file);
            Assert.DoesNotContain("event-1", protectedText);
            Assert.DoesNotContain("event-2", protectedText);
        }

        await Assert.ThrowsAsync<ApiException>(() => service.FlushAsync());

        Assert.Equal(1, service.PendingCount);
        var remaining = await queue.TakeBatchAsync(10);
        Assert.Equal("event-2", Assert.Single(remaining).Value.EventId);
        Directory.Delete(directory, recursive: true);
    }

    private static EventEnvelope CreateEvent(string id) => new(
        id,
        1,
        EventTypes.ContextHeartbeat,
        DateTimeOffset.UtcNow,
        "employee-1",
        "org-1",
        "session-1",
        "device-1",
        null,
        null,
        TraceId.New(),
        JsonSerializer.SerializeToElement(new { }));

    private sealed class PlaintextProtector : IEventProtector
    {
        public string Protect(string plaintext) => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(plaintext));

        public string Unprotect(string protectedText) => System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(protectedText));
    }

    private sealed class RecordingApiClient : IAnexApiClient
    {
        public Task<ApiResponse<T>> SendAsync<T>(HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<T?> PostAsync<T>(string path, object? body = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DeviceSessionResponse?> GetCurrentSessionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task ReportWorkspaceAsync(ContextHeartbeatPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReportWorkspaceChangedAsync(ContextChangedPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<EventBatchUploadResponse?> UploadEventsAsync(EventBatchUploadRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<EventBatchUploadResponse?>(new EventBatchUploadResponse(
                request.Events.Count,
                1,
                0,
                request.Events.Count - 1,
                request.Events.Select(value => new EventUploadItemResult(
                    value.EventId,
                    value.EventId == "event-1",
                    false,
                    value.EventId == "event-1" ? null : "rejected",
                    value.EventId == "event-1" ? null : "test rejection")).ToArray(),
                DateTimeOffset.UtcNow));
    }

    private sealed class UnusedApiClient : IAnexApiClient
    {
        public Task<ApiResponse<T>> SendAsync<T>(HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<T?> PostAsync<T>(string path, object? body = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DeviceSessionResponse?> GetCurrentSessionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task ReportWorkspaceAsync(ContextHeartbeatPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReportWorkspaceChangedAsync(ContextChangedPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<EventBatchUploadResponse?> UploadEventsAsync(EventBatchUploadRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<EventBatchUploadResponse?>(null);
    }
}
