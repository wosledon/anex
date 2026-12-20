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
using Anex.Core.Primitives;
using Anex.Domain;
using ApplicationException = Anex.Application.Common.ApplicationException;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;

namespace Anex.Application.Configuration;

public interface IConfigurationService
{
    Task<Result<PagedResponse<ConfigVersionView>>> GetVersionsAsync(int page, int pageSize);
    Task<Result<ConfigVersionView>> CreateVersionAsync(SaveConfigVersionRequest request);
    Task<Result<ConfigVersionView>> ValidateVersionAsync(string id);
    Task<Result<string>> DiffVersionsAsync(string id, string targetId);
    Task<Result<ConfigReleaseView>> PublishAsync(PublishConfigRequest request);
    Task<Result<ConfigReleaseView>> RollbackAsync(RollbackConfigRequest request);
    Task<Result<PagedResponse<ConfigReleaseView>>> GetReleasesAsync(int page, int pageSize);
    Task<Result<PagedResponse<SystemSettingView>>> GetSettingsAsync(int page, int pageSize);
    Task<Result<SystemSettingView>> SaveSettingAsync(SaveSettingRequest request);
    Task<Result<OperationResponse>> SetRunModeAsync(RunMode mode);
    Task<Result<DiagnosticsView>> GetDiagnosticsAsync();
    Task<Result<SystemSettingView>> SaveSystemSettingsAsync(Anex.Contracts.Configuration.UpdateSystemSettingsRequest request);
}

public sealed record ConfigVersionView(string Id, int Version, string SnapshotJson, string ContentHash,
    string CreatedBy, RunMode RunMode, ConfigStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? PublishedAt,
    string? ValidationSummary = null);

public sealed record SaveConfigVersionRequest(int Version, string SnapshotJson, RunMode RunMode);
public sealed record PublishConfigRequest(string ConfigVersionId, string ReleaseType, string ScopeJson,
    string ConfirmationToken, int? RollbackTargetVersion = null);
public sealed record RollbackConfigRequest(string ReleaseId, int TargetVersion, string ConfirmationToken);
public sealed record ConfigReleaseView(string Id, string ConfigVersionId, string ReleaseType, string ScopeJson,
    string CreatedBy, string? ConfirmedBy, ConfigStatus Status, int? RollbackTargetVersion, DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);
public sealed record SystemSettingView(string Key, string ValueJson, DateTimeOffset UpdatedAt, string UpdatedBy);
public sealed record SaveSettingRequest(string Key, string ValueJson);
public sealed record DiagnosticsView(string Status, string DatabaseProvider, string RunMode, int ActiveRouteCount,
    int PublishedConfigCount, int PendingOutboxCount, DateTimeOffset CheckedAt);
