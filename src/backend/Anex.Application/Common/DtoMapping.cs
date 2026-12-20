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

using Anex.Domain;
using ApplicationException = Anex.Application.Common.ApplicationException;
using CatalogContract = Anex.Contracts.Catalog;
using CatalogDomain = Anex.Domain.Catalog;
using CommonContract = Anex.Contracts.Common;
using CostContract = Anex.Contracts.Cost;
using CostDomain = Anex.Domain.Cost;
using EntityStatus = Anex.Domain.EntityStatus;
using ModelCapabilities = Anex.Domain.Catalog.ModelCapabilities;
using ModelProtocol = Anex.Domain.ModelProtocol;
using ResourceContract = Anex.Contracts.Resources;
using ResourceDomain = Anex.Domain.Resources;

namespace Anex.Application.Common;

public static class DtoMapping
{
    public static CommonContract.EntityStatus ToContract(EntityStatus status) => status switch
    {
        EntityStatus.Enabled => CommonContract.EntityStatus.Active,
        EntityStatus.Disabled => CommonContract.EntityStatus.Disabled,
        EntityStatus.Maintenance => CommonContract.EntityStatus.Maintenance,
        EntityStatus.Deprecated => CommonContract.EntityStatus.Deprecated,
        _ => CommonContract.EntityStatus.Inactive
    };

    public static EntityStatus ToDomain(CommonContract.EntityStatus status) => status switch
    {
        CommonContract.EntityStatus.Active => EntityStatus.Enabled,
        CommonContract.EntityStatus.Maintenance => EntityStatus.Maintenance,
        CommonContract.EntityStatus.Deprecated => EntityStatus.Deprecated,
        CommonContract.EntityStatus.Deleted => EntityStatus.Disabled,
        _ => EntityStatus.Disabled
    };

    public static CatalogContract.ModelProtocol ToContract(ModelProtocol protocol) => protocol switch
    {
        ModelProtocol.OpenAiCompletions => CatalogContract.ModelProtocol.OpenAiChatCompletions,
        ModelProtocol.OpenAiResponses => CatalogContract.ModelProtocol.OpenAiResponses,
        ModelProtocol.AnthropicMessages => CatalogContract.ModelProtocol.AnthropicMessages,
        ModelProtocol.Embeddings => CatalogContract.ModelProtocol.Embeddings,
        ModelProtocol.Rerank => CatalogContract.ModelProtocol.Rerank,
        _ => throw new ArgumentOutOfRangeException(nameof(protocol))
    };

    public static ModelProtocol ToDomain(CatalogContract.ModelProtocol protocol) => protocol switch
    {
        CatalogContract.ModelProtocol.OpenAiChatCompletions => ModelProtocol.OpenAiCompletions,
        CatalogContract.ModelProtocol.OpenAiResponses => ModelProtocol.OpenAiResponses,
        CatalogContract.ModelProtocol.AnthropicMessages => ModelProtocol.AnthropicMessages,
        CatalogContract.ModelProtocol.Embeddings => ModelProtocol.Embeddings,
        CatalogContract.ModelProtocol.Rerank => ModelProtocol.Rerank,
        _ => throw new ArgumentOutOfRangeException(nameof(protocol))
    };

    public static CatalogContract.ModelCapabilities ToContract(CatalogDomain.ModelCapabilities capabilities) => new(
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Text),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Multimodal),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.ToolCalling),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.StructuredOutput),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Embedding),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Rerank),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Multimodal),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Multimodal),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Multimodal),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Multimodal),
        capabilities.HasFlag(CatalogDomain.ModelCapabilities.Caching), 0, 0);

    public static CatalogDomain.ModelCapabilities ToDomain(CatalogContract.ModelCapabilities capabilities) =>
        (capabilities.Text ? CatalogDomain.ModelCapabilities.Text : CatalogDomain.ModelCapabilities.None) |
        (capabilities.Multimodal ? CatalogDomain.ModelCapabilities.Multimodal : CatalogDomain.ModelCapabilities.None) |
        (capabilities.ToolCalling ? CatalogDomain.ModelCapabilities.ToolCalling : CatalogDomain.ModelCapabilities.None) |
        (capabilities.StructuredOutput ? CatalogDomain.ModelCapabilities.StructuredOutput : CatalogDomain.ModelCapabilities.None) |
        (capabilities.Embeddings ? CatalogDomain.ModelCapabilities.Embedding : CatalogDomain.ModelCapabilities.None) |
        (capabilities.Rerank ? CatalogDomain.ModelCapabilities.Rerank : CatalogDomain.ModelCapabilities.None) |
        (capabilities.PromptCaching ? CatalogDomain.ModelCapabilities.Caching : CatalogDomain.ModelCapabilities.None) |
        CatalogDomain.ModelCapabilities.Streaming;

    public static CostContract.QuotaDimension ToContract(QuotaDimension dimension) => dimension switch
    {
        QuotaDimension.Requests => CostContract.QuotaDimension.Requests,
        QuotaDimension.InputTokens => CostContract.QuotaDimension.InputTokens,
        QuotaDimension.OutputTokens => CostContract.QuotaDimension.OutputTokens,
        QuotaDimension.TotalTokens => CostContract.QuotaDimension.TotalTokens,
        QuotaDimension.ConcurrentRequests => CostContract.QuotaDimension.ConcurrentRequests,
        QuotaDimension.Amount => CostContract.QuotaDimension.Money,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension))
    };

    public static QuotaDimension ToDomain(CostContract.QuotaDimension dimension) => dimension switch
    {
        CostContract.QuotaDimension.Requests => QuotaDimension.Requests,
        CostContract.QuotaDimension.InputTokens => QuotaDimension.InputTokens,
        CostContract.QuotaDimension.OutputTokens => QuotaDimension.OutputTokens,
        CostContract.QuotaDimension.TotalTokens => QuotaDimension.TotalTokens,
        CostContract.QuotaDimension.ConcurrentRequests => QuotaDimension.ConcurrentRequests,
        CostContract.QuotaDimension.Money => QuotaDimension.Amount,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension))
    };

    public static CostContract.QuotaPeriod ToContract(QuotaPeriod period) => period switch
    {
        QuotaPeriod.Minute or QuotaPeriod.Day => CostContract.QuotaPeriod.Daily,
        QuotaPeriod.Week => CostContract.QuotaPeriod.Weekly,
        QuotaPeriod.Month => CostContract.QuotaPeriod.Monthly,
        _ => CostContract.QuotaPeriod.Custom
    };

    public static QuotaPeriod ToDomain(CostContract.QuotaPeriod period) => period switch
    {
        CostContract.QuotaPeriod.Daily => QuotaPeriod.Day,
        CostContract.QuotaPeriod.Weekly => QuotaPeriod.Week,
        CostContract.QuotaPeriod.Monthly => QuotaPeriod.Month,
        _ => QuotaPeriod.Custom
    };

    public static CostContract.OverQuotaPolicy ToContract(OverQuotaPolicy policy) => policy switch
    {
        OverQuotaPolicy.Reject => CostContract.OverQuotaPolicy.Deny,
        OverQuotaPolicy.Queue => CostContract.OverQuotaPolicy.Queue,
        OverQuotaPolicy.Degrade => CostContract.OverQuotaPolicy.Degrade,
        OverQuotaPolicy.ReadOnly => CostContract.OverQuotaPolicy.ReadOnly,
        OverQuotaPolicy.NotifyAndAllow => CostContract.OverQuotaPolicy.NotifyThenAllow,
        _ => CostContract.OverQuotaPolicy.Deny
    };

    public static OverQuotaPolicy ToDomain(CostContract.OverQuotaPolicy policy) => policy switch
    {
        CostContract.OverQuotaPolicy.Deny => OverQuotaPolicy.Reject,
        CostContract.OverQuotaPolicy.Queue => OverQuotaPolicy.Queue,
        CostContract.OverQuotaPolicy.Degrade => OverQuotaPolicy.Degrade,
        CostContract.OverQuotaPolicy.ReadOnly => OverQuotaPolicy.ReadOnly,
        CostContract.OverQuotaPolicy.NotifyThenAllow => OverQuotaPolicy.NotifyAndAllow,
        _ => OverQuotaPolicy.Reject
    };

    public static ResourceContract.ResourceType ToContract(ResourceKind kind) => kind switch
    {
        ResourceKind.Prompt => ResourceContract.ResourceType.Prompt,
        ResourceKind.Skill => ResourceContract.ResourceType.Skill,
        ResourceKind.Tool => ResourceContract.ResourceType.Tool,
        ResourceKind.Mcp => ResourceContract.ResourceType.McpServer,
        ResourceKind.Agent => ResourceContract.ResourceType.Agent,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static ResourceKind ToDomain(ResourceContract.ResourceType type) => type switch
    {
        ResourceContract.ResourceType.Prompt => ResourceKind.Prompt,
        ResourceContract.ResourceType.Skill => ResourceKind.Skill,
        ResourceContract.ResourceType.Tool => ResourceKind.Tool,
        ResourceContract.ResourceType.McpServer => ResourceKind.Mcp,
        ResourceContract.ResourceType.Agent => ResourceKind.Agent,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}
