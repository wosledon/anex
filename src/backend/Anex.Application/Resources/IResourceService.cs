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

using Anex.Contracts.Common;
using Anex.Contracts.Resources;
using Anex.Core.Primitives;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Resources;

public interface IResourceService
{
    Task<Result<PagedResponse<ResourceSummary>>> GetResourcesAsync(string? type, string? search, int page, int pageSize);
    Task<Result<ResourceDetail>> GetResourceAsync(string id);
    Task<Result<ResourceSummary>> CreateResourceAsync(CreateResourceRequest request);
    Task<Result<ResourceSummary>> UpdateResourceAsync(string id, UpdateResourceRequest request);
    Task<Result<ResourceSummary>> PublishResourceAsync(string id, PublishResourceRequest request);
    Task<Result<ResourceAuthorization>> AuthorizeResourceAsync(CreateResourceAuthorizationRequest request);
    Task<Result<PagedResponse<ResourceObservation>>> GetObservationsAsync(string? type, int page, int pageSize);
    Task<Result<ResourceUsageInsights>> GetInsightsAsync();
    Task<Result<AssetSummary>> PromoteAssetAsync(PromoteAssetRequest request);
    Task<Result<PagedResponse<AssetSummary>>> GetAssetsAsync(int page, int pageSize);
    Task<Result<AssetDetail>> GetAssetAsync(string id);
    Task<Result<AssetSummary>> CreateAssetAsync(CreateAssetRequest request);
    Task<Result<AssetSummary>> UpdateAssetAsync(string id, UpdateAssetRequest request);
    Task<Result<string>> ExportResourcesAsync();
}

public interface IResourceUsageCollector
{
    Task CollectAsync(UsageEvent usageEvent, CancellationToken cancellationToken = default);
}
