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
using Anex.Contracts.Auth;
using Anex.Contracts.Catalog;
using Anex.Contracts.Common;
using Anex.Contracts.Employee;
using Anex.Contracts.Protocols;

namespace Anex.Contracts.Tests;

public sealed class FollowUpContractTests
{
    [Fact]
    public void AuthorizationCallback_ClientIdIsOptionalAndBackwardCompatible()
    {
        var callback = new AuthorizationCallbackRequest(
            "code",
            "state",
            "https://client.example/callback",
            "verifier",
            ClientId: "client-1");
        var json = JsonSerializer.Serialize(callback, ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        Assert.Equal("client-1", document.RootElement.GetProperty("clientId").GetString());

        var legacyJson = JsonSerializer.Serialize(
            new AuthorizationCallbackRequest("code", "state", "https://client.example/callback", "verifier"),
            ContractJson.DefaultOptions);
        using var legacyDocument = JsonDocument.Parse(legacyJson);
        Assert.False(legacyDocument.RootElement.TryGetProperty("clientId", out _));

        var legacy = JsonSerializer.Deserialize<AuthorizationCallbackRequest>(
            """{"code":"code","state":"state","redirectUri":"https://client.example/callback","codeVerifier":"verifier"}""",
            ContractJson.DefaultOptions);

        Assert.NotNull(legacy);
        Assert.Null(legacy.ClientId);
        Assert.Equal(ClientType.Web, legacy.ClientType);
    }

    [Fact]
    public void DevelopmentAndDeviceApprovalRequests_UseDocumentedFields()
    {
        var development = JsonSerializer.Serialize(new DevelopmentLoginRequest("employee-1"), ContractJson.DefaultOptions);
        var byUserCode = JsonSerializer.Serialize(new DeviceApprovalRequest(UserCode: "ABCD-EFGH"), ContractJson.DefaultOptions);
        var byRequestId = JsonSerializer.Serialize(new DeviceApprovalRequest(DeviceRequestId: "request-1"), ContractJson.DefaultOptions);

        using var developmentDocument = JsonDocument.Parse(development);
        using var userCodeDocument = JsonDocument.Parse(byUserCode);
        using var requestIdDocument = JsonDocument.Parse(byRequestId);
        Assert.Equal("employee-1", developmentDocument.RootElement.GetProperty("subject").GetString());
        Assert.Equal("ABCD-EFGH", userCodeDocument.RootElement.GetProperty("userCode").GetString());
        Assert.Equal("request-1", requestIdDocument.RootElement.GetProperty("deviceRequestId").GetString());
    }

    [Fact]
    public void DevelopmentLogin_ClientAndDeviceIdsAreOptionalAndSerializedWhenProvided()
    {
        var defaultJson = JsonSerializer.Serialize(
            new DevelopmentLoginRequest("employee-1"),
            ContractJson.DefaultOptions);
        var webJson = JsonSerializer.Serialize(
            new DevelopmentLoginRequest("employee-1", ClientId: "anex-web", DeviceId: "browser-device-1"),
            ContractJson.DefaultOptions);

        using var defaultDocument = JsonDocument.Parse(defaultJson);
        using var webDocument = JsonDocument.Parse(webJson);
        Assert.False(defaultDocument.RootElement.TryGetProperty("clientId", out _));
        Assert.False(defaultDocument.RootElement.TryGetProperty("deviceId", out _));
        Assert.Equal("anex-web", webDocument.RootElement.GetProperty("clientId").GetString());
        Assert.Equal("browser-device-1", webDocument.RootElement.GetProperty("deviceId").GetString());
    }

    [Fact]
    public void EmployeeOverview_UsesSafeEmployeeShapesAndDocumentedFields()
    {
        var capabilities = new ModelCapabilities(
            Text: true,
            Multimodal: false,
            ToolCalling: true,
            StructuredOutput: true,
            Embeddings: false,
            Rerank: false,
            AudioInput: false,
            AudioOutput: false,
            ImageInput: true,
            ImageOutput: false,
            PromptCaching: true,
            ContextWindow: 128_000,
            MaxOutputTokens: 8_192);
        var model = new EmployeeModelSummary(
            "model-1",
            "company-model",
            "Company Model",
            "Company model description",
            capabilities,
            ModelStatus.Active,
            99.5m,
            750m,
            ["code", "reasoning"]);
        var user = new UserInfoResponse("employee-1", "employee-1", "org-1", "session-1", ["employee"], "model:invoke");
        var overview = new EmployeeOverviewResponse(
            user,
            1,
            [model],
            2,
            [],
            [],
            OrganizationName: "Engineering",
            Greeting: "Hello",
            TodayTokenCount: 1_234,
            TodayEstimatedCost: new Money(0.25m, "CNY"),
            MonthlyBudgetRemainingPercent: 80m,
            QuickStartModels: [model]);

        var json = JsonSerializer.Serialize(overview, ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("Engineering", root.GetProperty("organizationName").GetString());
        Assert.Equal(1_234, root.GetProperty("todayTokenCount").GetInt64());
        Assert.Equal("company-model", root.GetProperty("models")[0].GetProperty("logicalName").GetString());
        Assert.False(root.GetProperty("models")[0].TryGetProperty("supplierId", out _));
        Assert.False(root.GetProperty("models")[0].TryGetProperty("upstreamModelId", out _));
        Assert.False(root.TryGetProperty("routeDecision", out _));
        Assert.False(root.TryGetProperty("endpoint", out _));
        Assert.False(root.TryGetProperty("credential", out _));
    }

    [Fact]
    public void EmployeeHelp_ContainsClientStepsFaqAndCredentialPolicy()
    {
        var response = new EmployeeHelpResponse(
            [new EmployeeHelpClient("copilot", "Code CLI", ["Install Anex CLI", "Run anex login"], Command: "anex login")],
            [new EmployeeHelpFaq("Do I need an API key?", "No long-term Anex API key is required.")],
            new EmployeeCredentialPolicy(false, 15, 8, true, true));

        var json = JsonSerializer.Serialize(response, ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("anex login", root.GetProperty("clients")[0].GetProperty("command").GetString());
        Assert.Equal("Do I need an API key?", root.GetProperty("faq")[0].GetProperty("question").GetString());
        Assert.False(root.GetProperty("credentialPolicy").GetProperty("requiresLongTermApiKey").GetBoolean());
    }

    [Fact]
    public void BatchContracts_UseNativeSnakeCaseAndExposeMetadataOnlyResults()
    {
        var nativeJson = JsonSerializer.Serialize(
            new OpenAiBatchCreateRequest("file-1", "/v1/chat/completions", "24h"),
            NativeContractJson.OpenAiOptions);
        var result = new BatchResultResponse(
            "batch-1",
            BatchStatus.Completed,
            new BatchResultSummary(1, 1, 0, 0, 10, 5, 15),
            OutputFileId: "output-file-1",
            Items:
            [
                new BatchResultItem("custom-1", 0, "succeeded", ResponseId: "response-1", OutputHash: "hash-1")
            ]);
        var resultJson = JsonSerializer.Serialize(result, ContractJson.DefaultOptions);

        using var nativeDocument = JsonDocument.Parse(nativeJson);
        using var resultDocument = JsonDocument.Parse(resultJson);
        Assert.Equal("file-1", nativeDocument.RootElement.GetProperty("input_file_id").GetString());
        Assert.Equal("24h", nativeDocument.RootElement.GetProperty("completion_window").GetString());
        Assert.False(resultDocument.RootElement.TryGetProperty("rawOutput", out _));
        Assert.False(resultDocument.RootElement.TryGetProperty("requestBody", out _));
        Assert.False(resultDocument.RootElement.GetProperty("items")[0].TryGetProperty("responseBody", out _));
    }

    [Fact]
    public void FileContracts_KeepMultipartAndContentOutOfSharedMetadata()
    {
        var upload = new FileUploadMetadataRequest("batch", "input.jsonl", "application/jsonl", 128, "sha256-hash");
        var uploadJson = JsonSerializer.Serialize(upload, ContractJson.DefaultOptions);
        var metadataJson = JsonSerializer.Serialize(
            new FileMetadataResponse("file-1", "input.jsonl", "application/jsonl", 128, "sha256-hash", "batch", FileStatus.Processed, DateTimeOffset.UnixEpoch),
            ContractJson.DefaultOptions);
        var nativeJson = JsonSerializer.Serialize(
            new OpenAiFileDeleteResponse("file-1", "file", true),
            NativeContractJson.OpenAiOptions);

        using var uploadDocument = JsonDocument.Parse(uploadJson);
        using var metadataDocument = JsonDocument.Parse(metadataJson);
        using var nativeDocument = JsonDocument.Parse(nativeJson);
        Assert.False(uploadDocument.RootElement.TryGetProperty("stream", out _));
        Assert.False(uploadDocument.RootElement.TryGetProperty("content", out _));
        Assert.False(metadataDocument.RootElement.TryGetProperty("supplierId", out _));
        Assert.False(metadataDocument.RootElement.TryGetProperty("endpoint", out _));
        Assert.True(nativeDocument.RootElement.GetProperty("deleted").GetBoolean());
    }

    [Fact]
    public void TokenCountContracts_UseNativeSnakeCaseAndReturnCountsOnly()
    {
        var openAiJson = JsonSerializer.Serialize(
            new OpenAiTokenCountResponse(InputTokens: 42, TotalTokens: 42, Estimated: true),
            NativeContractJson.OpenAiOptions);
        var anthropicJson = JsonSerializer.Serialize(
            new AnthropicTokenCountResponse(InputTokens: 43),
            NativeContractJson.AnthropicOptions);

        using var openAiDocument = JsonDocument.Parse(openAiJson);
        using var anthropicDocument = JsonDocument.Parse(anthropicJson);
        Assert.Equal(42, openAiDocument.RootElement.GetProperty("input_tokens").GetInt64());
        Assert.Equal(43, anthropicDocument.RootElement.GetProperty("input_tokens").GetInt64());
        Assert.False(openAiDocument.RootElement.TryGetProperty("prompt", out _));
        Assert.False(openAiDocument.RootElement.TryGetProperty("response", out _));
        Assert.False(anthropicDocument.RootElement.TryGetProperty("messages", out _));
    }
}
