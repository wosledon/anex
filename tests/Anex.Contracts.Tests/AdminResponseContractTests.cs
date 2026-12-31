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
// Modified to verify the exact slow-request count in the analytics contract (2026-12-31).

using System.Text.Json;
using Anex.Contracts.Admin;
using Anex.Contracts.Catalog;
using Anex.Contracts.Configuration;
using Anex.Contracts.Employee;
using Anex.Contracts.Identity;
using Anex.Contracts.Resources;
using Anex.Contracts.Security;
using Anex.Contracts.Telemetry;

namespace Anex.Contracts.Tests;

public sealed class AdminResponseContractTests
{
    [Fact]
    public void AdminOverview_UsesDocumentedResponseShape()
    {
        var checkedAt = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var response = new AdminOverviewResponse(
            new CallAnalyticsSummary(
                RequestCount: 100,
                SuccessCount: 99,
                FailureCount: 1,
                SuccessRate: 99m,
                InputTokens: 1_000,
                OutputTokens: 500,
                CachedInputTokens: 100,
                EstimatedCost: new Anex.Contracts.Common.Money(1.25m, "CNY"),
                AverageDurationMilliseconds: 500m,
                P50DurationMilliseconds: 450m,
                P95DurationMilliseconds: 900m,
                P99DurationMilliseconds: 1_200m,
                TimeoutCount: 1,
                SlowRequestRate: 0.01m,
                SlowRequestCount: 1),
            [],
            [],
            new ResourceUsageInsights(10, 8, 2, 3, [], []),
            [],
            checkedAt);

        var json = JsonSerializer.Serialize(response, Common.ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(100, root.GetProperty("analytics").GetProperty("requestCount").GetInt64());
        Assert.Equal(1, root.GetProperty("analytics").GetProperty("slowRequestCount").GetInt64());
        Assert.Equal(0, root.GetProperty("topModels").GetArrayLength());
        Assert.Equal(0, root.GetProperty("suppliers").GetArrayLength());
        Assert.Equal(10, root.GetProperty("resourceInsights").GetProperty("observedResourceCount").GetInt32());
        Assert.Equal(0, root.GetProperty("alerts").GetArrayLength());
        Assert.Equal(checkedAt, root.GetProperty("checkedAt").GetDateTimeOffset());
    }

    [Fact]
    public void DeveloperPortal_UsesSafeModelCatalogAndDocumentedFields()
    {
        var model = new EmployeeModelSummary(
            "model-1",
            "company-model",
            "Company Model",
            null,
            CreateCapabilities(),
            ModelStatus.Active,
            99m,
            500m,
            ["code"]);
        var response = new DeveloperPortalResponse(
            "/openapi/v1.json",
            [model],
            [],
            [],
            ["anex login", "anex token --print"],
            ["OpenAI Chat Completions", "OpenAI Responses", "Anthropic Messages"],
            "Native protocols are preserved; OpenAI and Anthropic are never converted.");

        var json = JsonSerializer.Serialize(response, Common.ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("/openapi/v1.json", root.GetProperty("openApiUrl").GetString());
        Assert.Equal("company-model", root.GetProperty("models")[0].GetProperty("logicalName").GetString());
        Assert.False(root.GetProperty("models")[0].TryGetProperty("supplierId", out _));
        Assert.False(root.GetProperty("models")[0].TryGetProperty("upstreamModelId", out _));
        Assert.Equal("anex login", root.GetProperty("commands")[0].GetString());
        Assert.Contains("never converted", root.GetProperty("protocolBoundary").GetString());
    }

    [Fact]
    public void SystemSettings_UsesDocumentedSectionsWithoutSecrets()
    {
        var response = new SystemSettingsResponse(
            new RuntimeSettings("http://127.0.0.1:5080", "Information", new Dictionary<string, bool>(), false, OperatingMode.Normal),
            new OrganizationSyncSettings("HrApi", "Daily", "Enterprise", "Bearer", null, "ExponentialBackoff",
                OrganizationConflictResolution.AuthoritativeSourceWins, false),
            new SecuritySettings("DataProtection", new RetentionPolicy("None", "None", 30, 365, null), 15, 8,
                DataClassification.Internal),
            new NotificationSettings([], []),
            new ObservabilitySettings(false, null, 5),
            new ExternalKeyManagementSettings("None", false, null, null),
            "CNY",
            1);

        var json = JsonSerializer.Serialize(response, Common.ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("HrApi", root.GetProperty("organizationSync").GetProperty("source").GetString());
        Assert.Equal(15, root.GetProperty("security").GetProperty("accessTokenMinutes").GetInt32());
        Assert.False(root.GetProperty("observability").GetProperty("enabled").GetBoolean());
        Assert.False(root.GetProperty("keyManagement").GetProperty("enabled").GetBoolean());
        Assert.DoesNotContain("clientSecret", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.False(root.GetProperty("security").TryGetProperty("accessToken", out _));
        Assert.False(root.GetProperty("security").TryGetProperty("refreshToken", out _));
    }

    [Fact]
    public void Diagnostics_UsesCurrentShapeAndDocumentedOperationalChecks()
    {
        var checkedAt = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var response = new DiagnosticsResponse(
            true,
            true,
            3,
            [new ConfigDiagnosticInstance("node-1", true, 3, checkedAt)],
            [],
            checkedAt,
            ConnectivityChecks: [new SystemDiagnosticCheck("database", true, 12)],
            ConfigurationValidation: new ConfigValidationResult(ConfigValidationStatus.Valid, true, true, true, []),
            FaultImpactAnalyses:
            [
                new FaultImpactAnalysis("analysis-1", "supplier", "supplier-1", ["org-1"], ["model-1"], "warning",
                    "One supplier is unhealthy.", checkedAt)
            ],
            RequestReplaySupported: true);

        var json = JsonSerializer.Serialize(response, Common.ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.True(root.GetProperty("serviceHealthy").GetBoolean());
        Assert.Equal(3, root.GetProperty("activeVersion").GetInt64());
        Assert.Equal("node-1", root.GetProperty("instances")[0].GetProperty("instanceId").GetString());
        Assert.True(root.GetProperty("connectivityChecks")[0].GetProperty("healthy").GetBoolean());
        Assert.Equal("valid", root.GetProperty("configurationValidation").GetProperty("status").GetString());
        Assert.Equal("supplier-1", root.GetProperty("faultImpactAnalyses")[0].GetProperty("objectId").GetString());
        Assert.True(root.GetProperty("requestReplaySupported").GetBoolean());
    }

    private static ModelCapabilities CreateCapabilities() =>
        new(
            Text: true,
            Multimodal: false,
            ToolCalling: true,
            StructuredOutput: true,
            Embeddings: false,
            Rerank: false,
            AudioInput: false,
            AudioOutput: false,
            ImageInput: false,
            ImageOutput: false,
            PromptCaching: false,
            ContextWindow: 128_000,
            MaxOutputTokens: 8_192);
}
