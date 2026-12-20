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

using System.Text.Json;

namespace Anex.Domain.Configuration;

public sealed class OutboxEvent : AggregateRoot
{
    public OutboxEvent(Guid id, string eventId, string eventType, string payloadJson,
        DateTimeOffset occurredAt) : base(id)
    {
        EventId = eventId;
        EventType = eventType;
        PayloadJson = Validate(payloadJson);
        OccurredAt = occurredAt;
        Status = "Pending";
        NextAttemptAt = occurredAt;
    }

    private OutboxEvent() : base(Guid.NewGuid()) { }

    public string EventId { get; private set; } = string.Empty;
    public string EventType { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public DateTimeOffset OccurredAt { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public int AttemptCount { get; private set; }
    public DateTimeOffset? NextAttemptAt { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public string? LastErrorCode { get; private set; }

    public void MarkDelivered(DateTimeOffset now)
    {
        Status = "Delivered";
        DeliveredAt = now;
        NextAttemptAt = null;
    }

    public void MarkFailed(string errorCode, DateTimeOffset now, TimeSpan backoff)
    {
        AttemptCount++;
        LastErrorCode = errorCode;
        NextAttemptAt = now + backoff;
        Status = AttemptCount >= 10 ? "DeadLettered" : "Pending";
    }

    private static string Validate(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Outbox payload must be a JSON object.", nameof(payloadJson));
            }
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Outbox payload must be valid JSON.", nameof(payloadJson), exception);
        }

        return payloadJson;
    }
}
