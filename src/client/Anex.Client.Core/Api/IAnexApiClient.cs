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

using Anex.Contracts.Auth;
using Anex.Contracts.Telemetry;

namespace Anex.Client.Core.Api;

public interface IAnexApiClient
{
    Task<ApiResponse<T>> SendAsync<T>(
        HttpMethod method,
        string path,
        object? body = null,
        CancellationToken cancellationToken = default);

    Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken = default);

    Task<T?> PostAsync<T>(string path, object? body = null, CancellationToken cancellationToken = default);

    Task<DeviceSessionResponse?> GetCurrentSessionAsync(CancellationToken cancellationToken = default);

    Task ReportWorkspaceAsync(ContextHeartbeatPayload payload, CancellationToken cancellationToken = default);

    Task ReportWorkspaceChangedAsync(ContextChangedPayload payload, CancellationToken cancellationToken = default);

    Task<EventBatchUploadResponse?> UploadEventsAsync(EventBatchUploadRequest request, CancellationToken cancellationToken = default);
}
