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

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Configuration;
using Anex.Contracts.Auth;
using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anex.Client.Core.Workspace;

public sealed class WorkspaceService : IWorkspaceService
{
    private const string FileName = "workspace.json";
    private readonly IAnexApiClient _apiClient;
    private readonly ITokenService _tokenService;
    private readonly ClientType _clientType;
    private readonly ILogger<WorkspaceService> _logger;

    public WorkspaceService(
        IAnexApiClient apiClient,
        ITokenService tokenService,
        ClientType clientType,
        ILogger<WorkspaceService>? logger = null)
    {
        _apiClient = apiClient;
        _tokenService = tokenService;
        _clientType = clientType;
        _logger = logger ?? NullLogger<WorkspaceService>.Instance;
    }

    public async Task<WorkspaceContext> InitializeAsync(string directory, CancellationToken cancellationToken = default)
    {
        var fullPath = AnexPaths.EnsureDirectory(directory);
        var configDirectory = Path.Combine(fullPath, ".anex");
        Directory.CreateDirectory(configDirectory);
        var path = Path.Combine(configDirectory, FileName);
        if (File.Exists(path))
        {
            return await ReadAsync(path, cancellationToken) ?? throw new InvalidOperationException("The workspace configuration was empty.");
        }

        var remote = TryGetGitRemote(fullPath);
        var now = DateTimeOffset.UtcNow;
        var tokenStatus = await _tokenService.GetStatusAsync(cancellationToken);
        var context = new WorkspaceContext(
            $"ws_{Guid.NewGuid():N}",
            Path.GetFileName(fullPath.TrimEnd(Path.DirectorySeparatorChar)) is { Length: > 0 } name ? name : "Anex workspace",
            ProjectCode: null,
            ProjectName: null,
            RepoRemoteHash: remote is null ? null : Hash(remote),
            LocalPathHash: Hash(Path.GetFullPath(fullPath)),
            OrgNodeId: tokenStatus.OrganizationId ?? string.Empty,
            ClientType: _clientType.ToString(),
            StartedAt: now,
            LastSeenAt: now);
        await WriteAsync(path, context, cancellationToken);
        _logger.LogInformation("Initialized Anex workspace {WorkspaceId}.", context.WorkspaceId);
        return context;
    }

    public async Task<WorkspaceContext?> GetCurrentAsync(string? directory = null, CancellationToken cancellationToken = default)
    {
        var root = AnexPaths.EnsureDirectory(directory ?? Directory.GetCurrentDirectory());
        var direct = Path.Combine(root, ".anex", FileName);
        if (File.Exists(direct))
        {
            return await ReadAsync(direct, cancellationToken);
        }

        for (var current = new DirectoryInfo(root); current is not null; current = current.Parent)
        {
            var candidate = Path.Combine(current.FullName, ".anex", FileName);
            if (File.Exists(candidate))
            {
                return await ReadAsync(candidate, cancellationToken);
            }
        }

        return null;
    }

    public async Task ReportHeartbeatAsync(WorkspaceContext context, CancellationToken cancellationToken = default)
    {
        var workspace = context with { LastSeenAt = DateTimeOffset.UtcNow };
        var payload = new ContextHeartbeatPayload(
            workspace,
            ActiveAgent: null,
            ActivePrompts: Array.Empty<ActiveResourceSummary>(),
            ActiveSkills: Array.Empty<ActiveResourceSummary>(),
            ActiveTools: Array.Empty<ActiveResourceSummary>(),
            ActiveMcpServers: Array.Empty<ActiveResourceSummary>());
        await _apiClient.ReportWorkspaceAsync(payload, cancellationToken);
    }

    public async Task ReportChangedAsync(WorkspaceContext context, string changeType, CancellationToken cancellationToken = default)
    {
        var workspace = context with { LastSeenAt = DateTimeOffset.UtcNow };
        var current = new ContextHeartbeatPayload(
            workspace,
            ActiveAgent: null,
            ActivePrompts: Array.Empty<ActiveResourceSummary>(),
            ActiveSkills: Array.Empty<ActiveResourceSummary>(),
            ActiveTools: Array.Empty<ActiveResourceSummary>(),
            ActiveMcpServers: Array.Empty<ActiveResourceSummary>());
        await _apiClient.ReportWorkspaceChangedAsync(new ContextChangedPayload(workspace, changeType, Previous: null, Current: current), cancellationToken);
    }

    private static async Task<WorkspaceContext?> ReadAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<WorkspaceContext>(stream, ContractJson.DefaultOptions, cancellationToken);
    }

    private static async Task WriteAsync(string path, WorkspaceContext context, CancellationToken cancellationToken)
    {
        var temporary = path + ".pending";
        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, context, ContractJson.DefaultOptions, cancellationToken);
        }

        File.Move(temporary, path, overwrite: true);
    }

    private static string? TryGetGitRemote(string directory)
    {
        try
        {
            var startInfo = new ProcessStartInfo("git")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            startInfo.ArgumentList.Add("-C");
            startInfo.ArgumentList.Add(directory);
            startInfo.ArgumentList.Add("config");
            startInfo.ArgumentList.Add("--get");
            startInfo.ArgumentList.Add("remote.origin.url");
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            var output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit(5000);
            return process.ExitCode == 0 && output.Length > 0 ? output : null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static string Hash(string value)
    {
        var normalized = value.Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
    }
}
