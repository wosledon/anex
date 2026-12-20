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
using Anex.Contracts.Protocols;
using Anex.Contracts.Routing;
using Anex.Contracts.Telemetry;
using Anex.Core.Primitives;

namespace Anex.Contracts.Tests;

public sealed class JsonContractTests
{
    [Fact]
    public void ProblemDetails_UsesCamelCaseExtensionsAndStringTraceId()
    {
        var traceId = TraceId.New();
        var problem = ProblemDetails.Create(
            404,
            "Model not found",
            "https://anex.example/problems/model-not-found",
            traceId,
            "The model does not exist.",
            "/v1/chat/completions",
            "model_not_found");

        var json = JsonSerializer.Serialize(problem, ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);

        Assert.Equal(404, document.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(traceId.Value, document.RootElement.GetProperty("traceId").GetString());
        Assert.Equal("model_not_found", document.RootElement.GetProperty("code").GetString());
        Assert.False(document.RootElement.TryGetProperty("TraceId", out _));
    }

    [Fact]
    public void EventEnvelope_UsesDocumentedSnakeCaseFields()
    {
        var traceId = TraceId.New();
        var occurredAt = DateTimeOffset.Parse("2026-01-01T00:00:00Z");
        var envelope = new EventEnvelope<ContextHeartbeatPayload>(
            "event-1",
            1,
            EventTypes.ContextHeartbeat,
            occurredAt,
            "employee-1",
            "org-1",
            "session-1",
            "device-1",
            "workspace-1",
            null,
            traceId,
            new ContextHeartbeatPayload(
                new WorkspaceContext(
                    "workspace-1",
                    "Workspace",
                    null,
                    null,
                    null,
                    null,
                    "org-1",
                    "code-cli",
                    occurredAt,
                    occurredAt),
                null,
                [],
                [],
                [],
                []));

        var json = JsonSerializer.Serialize(envelope, ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);

        Assert.Equal("event-1", document.RootElement.GetProperty("event_id").GetString());
        Assert.Equal("context.heartbeat", document.RootElement.GetProperty("event_type").GetString());
        Assert.Equal(traceId.Value, document.RootElement.GetProperty("trace_id").GetString());
        Assert.True(document.RootElement.GetProperty("payload").TryGetProperty("workspace", out _));
    }

    [Fact]
    public void SupplierCredentialSummary_NeverSerializesSecret()
    {
        var credential = new SupplierCredentialSummary(
            "credential-1",
            "primary",
            "https://provider.example/v1",
            null,
            EntityStatus.Active,
            true);

        var json = JsonSerializer.Serialize(credential, ContractJson.DefaultOptions);

        Assert.Contains("hasSecret", json);
        Assert.DoesNotContain("\"secret\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("apiKey", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PersonalRoute_ContainsNoOrganizationConditions()
    {
        var request = new CreatePersonalRouteRequest(
            "model-1",
            "Model",
            PersonalRouteStrategy.LowestCost,
            "supplier-1",
            "upstream-model-1");

        var json = JsonSerializer.Serialize(request, ContractJson.DefaultOptions);
        using var document = JsonDocument.Parse(json);

        Assert.Equal("lowestCost", document.RootElement.GetProperty("strategy").GetString());
        Assert.False(document.RootElement.TryGetProperty("orgNodeId", out _));
        Assert.False(document.RootElement.TryGetProperty("conditions", out _));
        Assert.Equal(3, Enum.GetValues<PersonalRouteStrategy>().Length);
    }

    [Fact]
    public void NativeProtocols_UseSnakeCaseWithoutRenamingProtocolShapes()
    {
        var request = new OpenAiChatCompletionRequest(
            "company-model",
            [new OpenAiChatMessage("user", JsonSerializer.SerializeToElement("hello"))],
            MaxCompletionTokens: 100,
            Stream: true);
        var openAiJson = JsonSerializer.Serialize(request, NativeContractJson.OpenAiOptions);
        var anthropicJson = JsonSerializer.Serialize(
            new AnthropicMessagesRequest("company-model", 100, [new AnthropicMessage("user", JsonSerializer.SerializeToElement("hello"))]),
            NativeContractJson.AnthropicOptions);

        using var openAi = JsonDocument.Parse(openAiJson);
        using var anthropic = JsonDocument.Parse(anthropicJson);
        Assert.Equal(100, openAi.RootElement.GetProperty("max_completion_tokens").GetInt32());
        Assert.Equal(100, anthropic.RootElement.GetProperty("max_tokens").GetInt32());
        Assert.False(openAi.RootElement.TryGetProperty("MaxCompletionTokens", out _));
        Assert.False(anthropic.RootElement.TryGetProperty("MaxTokens", out _));
    }
}
