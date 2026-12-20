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

namespace Anex.Domain.Cost;

public sealed class RateLimitRule : AggregateRoot
{
    public RateLimitRule(Guid id, string name, string subjectType, Guid subjectId, Guid? modelId,
        Guid? supplierId, decimal? requestsPerSecond, long? inputTokensPerMinute,
        long? outputTokensPerMinute, int? maxConcurrentRequests, string queuePolicy) : base(id)
    {
        Name = name;
        SubjectType = subjectType;
        SubjectId = subjectId;
        ModelId = modelId;
        SupplierId = supplierId;
        RequestsPerSecond = requestsPerSecond;
        InputTokensPerMinute = inputTokensPerMinute;
        OutputTokensPerMinute = outputTokensPerMinute;
        MaxConcurrentRequests = maxConcurrentRequests;
        QueuePolicy = queuePolicy;
        Status = EntityStatus.Enabled;
    }

    private RateLimitRule() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public string SubjectType { get; private set; } = string.Empty;
    public Guid SubjectId { get; private set; }
    public Guid? ModelId { get; private set; }
    public Guid? SupplierId { get; private set; }
    public decimal? RequestsPerSecond { get; private set; }
    public long? InputTokensPerMinute { get; private set; }
    public long? OutputTokensPerMinute { get; private set; }
    public int? MaxConcurrentRequests { get; private set; }
    public string QueuePolicy { get; private set; } = string.Empty;
    public EntityStatus Status { get; private set; }
}
