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

namespace Anex.Domain;

public enum EntityStatus
{
    Disabled = 0,
    Enabled = 1,
    Maintenance = 2,
    Deprecated = 3
}

public enum ModelProtocol
{
    OpenAiCompletions = 0,
    OpenAiResponses = 1,
    AnthropicMessages = 2,
    Embeddings = 3,
    Rerank = 4
}

public enum RouteStrategy
{
    Priority = 0,
    Weighted = 1,
    LowestCost = 2,
    LowestLatency = 3,
    Affinity = 4
}

public enum DataScopeKind
{
    Enterprise = 0,
    Organization = 1,
    Self = 2,
    Workload = 3,
    Custom = 4
}

public enum QuotaDimension
{
    Requests = 0,
    InputTokens = 1,
    OutputTokens = 2,
    TotalTokens = 3,
    ConcurrentRequests = 4,
    Amount = 5
}

public enum QuotaPeriod
{
    Minute = 0,
    Day = 1,
    Week = 2,
    Month = 3,
    Custom = 4
}

public enum OverQuotaPolicy
{
    Reject = 0,
    Queue = 1,
    Degrade = 2,
    ReadOnly = 3,
    NotifyAndAllow = 4
}

public enum ResourceKind
{
    Prompt = 0,
    Skill = 1,
    Tool = 2,
    Mcp = 3,
    Agent = 4
}

public enum AssetLifecycle
{
    Draft = 0,
    Enabled = 1,
    Disabled = 2,
    Migrated = 3,
    Archived = 4,
    Deleted = 5
}

public enum AlertCategory
{
    Operational = 0,
    Cost = 1,
    Security = 2,
    Model = 3
}

public enum AlertStatus
{
    Open = 0,
    Acknowledged = 1,
    Investigating = 2,
    Resolved = 3,
    Closed = 4
}

public enum AlertSeverity
{
    Info = 0,
    Warning = 1,
    Critical = 2,
    Emergency = 3
}

public enum DataClassification
{
    Public = 0,
    Internal = 1,
    Confidential = 2,
    Sensitive = 3
}

public enum SecurityRisk
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

public enum ConfigStatus
{
    Draft = 0,
    Validated = 1,
    Published = 2,
    RolledBack = 3
}

public enum RunMode
{
    Normal = 0,
    ReadOnly = 1,
    Maintenance = 2,
    Degraded = 3,
    Emergency = 4
}
