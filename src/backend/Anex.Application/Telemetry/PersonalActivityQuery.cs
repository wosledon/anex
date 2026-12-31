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
// Modified to show safe personal error codes without exposing source messages (2026-12-31).

using System.Globalization;
using System.Text.Json;
using Anex.Contracts.Common;
using Anex.Contracts.Telemetry;
using Anex.Domain.Telemetry;
using ApplicationException = Anex.Application.Common.ApplicationException;

namespace Anex.Application.Telemetry;

internal sealed class PersonalActivityQuery
{
    private sealed record ActivityKey(Guid Id, DateTimeOffset OccurredAt, bool IsEvent);
    internal const int BatchSize = 500;
    private readonly IQueryable<ActivityRow> _stored;
    private readonly IQueryable<UsageEvent> _events;
    private readonly EventWindow? _window;

    public PersonalActivityQuery(IQueryable<CallRecord> calls, IQueryable<UsageEvent> events,
        IQueryable<ApprovalEvent> approvals, string? search, long minimumDuration = 0)
    {
        _events = events;
        _stored = calls.Select(c => new ActivityRow
        {
            Id = c.Id,
            OccurredAt = c.StartedAt,
            TraceId = c.TraceId,
            Type = "model",
            Result = c.Success ? "success" : "failed",
            Resource = c.ModelCode,
            ResourceId = c.ResourceId ?? c.ModelCode,
            Version = c.ResourceVersion,
            Tokens = c.InputTokens + c.OutputTokens,
            Cost = c.SupplierReportedCost ?? c.EstimatedCost,
            Currency = c.Currency,
            DurationMilliseconds = c.DurationMs,
            ErrorCode = c.ErrorCode,
            Server = null,
            Tool = null
        }).Concat(approvals.Select(a => new ActivityRow
        {
            Id = a.Id,
            OccurredAt = a.Status == "requested" ? a.RequestedAt : a.ResolvedAt ?? a.RequestedAt,
            TraceId = a.TraceId,
            Type = "approval",
            Result = a.Status == "requested" ? "pending" : a.Status,
            Resource = a.ToolName,
            ResourceId = a.SourceApprovalId == "" ? a.EventId : a.SourceApprovalId,
            Server = a.McpServer,
            Tool = a.McpTool,
            Version = null,
            Tokens = 0,
            Cost = null,
            Currency = null,
            DurationMilliseconds = 0,
            ErrorCode = null
        }));

        if (search is not null || minimumDuration > 0)
        {
            _window = new EventWindow(events, search, minimumDuration);
        }
        else
        {
            _stored = _stored.Concat(EventRows(events));
        }
    }

    public (long Completed, long Successful) CompletedCalls()
    {
        var totals = _stored.GroupBy(_ => 1).Select(g => new
        {
            Count = g.LongCount(),
            Successful = g.LongCount(r => r.Result == "success")
        }).SingleOrDefault();
        var count = totals?.Count ?? 0;
        var successful = totals?.Successful ?? 0;
        if (_window is not null)
        {
            count += _window.CountRemaining(0);
            successful += _window.Successful;
        }
        return (count, successful);
    }

    public PagedResponse<PersonalActivityRecord> Page(int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, BatchSize);
        var total = _stored.LongCount() + (_window?.CountRemaining(pageSize) ?? 0);
        var offset = (page - 1L) * pageSize;
        if (offset >= total) return new([], page, pageSize, total);

        ActivityRow[] items;
        if (_window is null)
        {
            if (offset > int.MaxValue) throw new ApplicationException(400, "page-out-of-range", "The requested page is too large.");
            items = Ordered(_stored).Skip((int)offset).Take(pageSize).ToArray();
        }
        else
        {
            if (offset > pageSize) _window.Restart();
            items = ReadBatch(pageSize, SkipMerged(offset));
        }
        return new(ToRecords(items), page, pageSize, total);
    }

    public IEnumerable<PersonalActivityRecord> Export()
    {
        ActivityKey? after = null;
        while (true)
        {
            var batch = ReadBatch(BatchSize, after);
            foreach (var row in ToRecords(batch)) yield return row;
            if (batch.Length < BatchSize) yield break;
            after = new(batch[^1].Id, batch[^1].OccurredAt, false);
        }
    }

    private static IOrderedQueryable<ActivityRow> Ordered(IQueryable<ActivityRow> rows) =>
        rows.OrderByDescending(r => r.OccurredAt).ThenByDescending(r => r.Id);

    private IQueryable<ActivityRow> StoredAfter(ActivityKey? after)
    {
        if (after is null) return _stored;
        var time = after.OccurredAt;
        var id = after.Id;
        return _stored.Where(r => r.OccurredAt < time || r.OccurredAt == time && r.Id.CompareTo(id) < 0);
    }

    private ActivityKey? SkipMerged(long offset)
    {
        ActivityKey? after = null;
        while (offset > 0 && _window is not null)
        {
            var size = (int)Math.Min(offset, BatchSize);
            var stored = Ordered(StoredAfter(after)).Take(size).Select(r => new ActivityKey(r.Id, r.OccurredAt, false)).ToArray();
            var keys = stored.Concat(_window.Peek(size)).OrderByDescending(k => k.OccurredAt).ThenByDescending(k => k.Id).Take(size).ToArray();
            if (keys.Length == 0) break;
            _window.Consume(keys.Count(k => k.IsEvent));
            after = keys.LastOrDefault(k => !k.IsEvent) ?? after;
            offset -= keys.Length;
        }
        return after;
    }

    private ActivityRow[] ReadBatch(int size, ActivityKey? after)
    {
        var query = Ordered(StoredAfter(after)).Take(size);
        if (_window is null) return query.ToArray();

        var keys = _window.Peek(size).Select(k => k.Id).ToArray();
        var events = EventRows(_events).Where(r => keys.Contains(r.Id)).ToArray();
        var rows = query.ToArray().Concat(events).OrderByDescending(r => r.OccurredAt).ThenByDescending(r => r.Id).Take(size).ToArray();
        _window.Consume(rows.Count(r => r.Type is "tool" or "mcp"));
        return rows;
    }

    private PersonalActivityRecord[] ToRecords(ActivityRow[] rows)
    {
        var ids = rows.Where(r => r.Type is "tool" or "mcp").Select(r => r.Id).ToArray();
        if (ids.Length == 0) return rows.Select(r => r.ToRecord(null)).ToArray();
        var payloads = _events.Where(e => ids.Contains(e.Id)).Select(e => new { e.Id, e.PayloadJson })
            .ToDictionary(e => e.Id, e => e.PayloadJson);
        return rows.Select(r => r.ToRecord(payloads.GetValueOrDefault(r.Id))).ToArray();
    }

    private static IQueryable<ActivityRow> EventRows(IQueryable<UsageEvent> events) => events.Select(e => new ActivityRow
    {
        Id = e.Id,
        OccurredAt = e.OccurredAt,
        TraceId = e.TraceId,
        Type = e.EventType == EventTypes.ToolCompleted || e.EventType == EventTypes.ToolFailed ? "tool" : "mcp",
        Result = e.EventType == EventTypes.ToolCompleted || e.EventType == EventTypes.McpToolCompleted ? "success" : "failed",
        Resource = "",
        ResourceId = null,
        Version = null,
        Tokens = 0,
        Cost = null,
        Currency = null,
        DurationMilliseconds = 0,
        ErrorCode = null,
        Server = null,
        Tool = null
    });

    private sealed class ActivityRow
    {
        public required Guid Id { get; init; }
        public required DateTimeOffset OccurredAt { get; init; }
        public required string TraceId { get; init; }
        public required string Type { get; init; }
        public required string Result { get; init; }
        public string Resource { get; init; } = "";
        public string? ResourceId { get; init; }
        public string? Version { get; init; }
        public long Tokens { get; init; }
        public decimal? Cost { get; init; }
        public string? Currency { get; init; }
        public long DurationMilliseconds { get; init; }
        public string? ErrorCode { get; init; }
        public string? Server { get; init; }
        public string? Tool { get; init; }

        public PersonalActivityRecord ToRecord(string? payloadJson)
        {
            var metadata = payloadJson is null ? default : EventMetadata.Parse(payloadJson);
            var name = Tool ?? metadata.Tool ?? Resource;
            var server = Server ?? metadata.Server;
            var resource = string.IsNullOrEmpty(server) ? name : string.IsNullOrEmpty(name) ? server : $"{server}/{name}";
            var resourceId = metadata.ResourceId ?? server ?? name;
            if (string.IsNullOrEmpty(resource)) resource = ResourceId ?? resourceId ?? Type;
            if (string.IsNullOrEmpty(resourceId)) resourceId = Id.ToString();
            return new(Id.ToString(), OccurredAt, resource, Type, Result, Tokens,
                Cost is { } cost ? new Money(cost, Currency!) : null,
                Type is "tool" or "mcp" ? metadata.Duration : DurationMilliseconds, TraceId,
                string.IsNullOrEmpty(ResourceId) ? resourceId : ResourceId,
                Version ?? metadata.Version, SafeErrorCode(ErrorCode ?? metadata.ErrorCode));
        }

        private static string? SafeErrorCode(string? value)
        {
            var code = value?.Trim().ToLowerInvariant();
            return code switch
            {
                null or "" => null,
                "denied" or "permission_denied" or "security_policy_denied" or "model_access_denied" or "content_blocked" or
                    "syntax" or "timeout" or "request_timeout" or "upstream_error" or "upstream_unavailable" or
                    "rate_limit" or "rate_limited" or "overloaded" or "no_healthy_upstream" or "exchange_rate_missing" or
                    "stream_interrupted" or "request_cancelled" or "internal_error" or "invocation_incomplete" => code,
                _ => "invocation_failed"
            };
        }
    }

    private readonly record struct EventMetadata(string? Tool, string? Server, string? ResourceId,
        string? Version, long Duration, string? ErrorCode)
    {
        public bool Matches(string term, string traceId) => traceId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            Tool?.Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
            Server?.Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
            ResourceId?.Contains(term, StringComparison.OrdinalIgnoreCase) == true;

        public static EventMetadata Parse(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var root = document.RootElement;
                string? Read(params string[] keys)
                {
                    foreach (var key in keys)
                    {
                        if (root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
                            value.GetString() is { Length: > 0 } text) return text;
                    }
                    return null;
                }
                var duration = root.TryGetProperty("duration_milliseconds", out var value) ? value.ToString() : null;
                return new(Read("tool_name", "mcp_tool"), Read("server_id", "mcp_server"), Read("resource_id"),
                    Read("resource_version", "tool_version", "version"),
                    long.TryParse(duration, NumberStyles.None, CultureInfo.InvariantCulture, out var ms) ? ms : 0,
                    Read("error_code"));
            }
            catch (JsonException)
            {
                return default;
            }
        }
    }

    // Resource names and durations live in event metadata, not relational columns. Filter those keys in
    // bounded batches, then fetch and order only the requested records without provider-specific JSON SQL.
    private sealed class EventWindow(IQueryable<UsageEvent> events, string? search, long minimumDuration)
    {
        private readonly Queue<ActivityKey> _ready = new();
        private DateTimeOffset? _before;
        private Guid _lastId;
        private bool _finished;
        public long Successful { get; private set; }

        public void Restart()
        {
            _ready.Clear();
            _before = null;
            _finished = false;
            Successful = 0;
        }

        public long CountRemaining(int keep)
        {
            long count = 0;
            while (ReadBatch())
            {
                while (_ready.Count > keep)
                {
                    _ready.Dequeue();
                    count++;
                }
            }
            return count + _ready.Count;
        }

        public ActivityKey[] Peek(int size)
        {
            while (!_finished && _ready.Count < size)
            {
                if (!ReadBatch()) break;
            }
            return _ready.Take(size).ToArray();
        }

        public void Consume(int count)
        {
            for (var i = 0; i < count; i++) _ready.Dequeue();
        }

        private bool ReadBatch()
        {
            if (_finished) return false;
            var query = events;
            if (_before is { } before)
            {
                var lastId = _lastId;
                query = query.Where(e => e.OccurredAt < before || e.OccurredAt == before && e.Id.CompareTo(lastId) < 0);
            }
            var batch = query.OrderByDescending(e => e.OccurredAt).ThenByDescending(e => e.Id).Take(BatchSize)
                .Select(e => new { e.Id, e.OccurredAt, e.EventType, e.TraceId, e.PayloadJson }).ToArray();
            foreach (var item in batch)
            {
                var metadata = EventMetadata.Parse(item.PayloadJson);
                if (metadata.Duration < minimumDuration ||
                    search is not null && !metadata.Matches(search, item.TraceId)) continue;
                _ready.Enqueue(new ActivityKey(item.Id, item.OccurredAt, true));
                if (item.EventType is EventTypes.ToolCompleted or EventTypes.McpToolCompleted) Successful++;
            }
            _finished = batch.Length < BatchSize;
            if (!_finished)
            {
                _before = batch[^1].OccurredAt;
                _lastId = batch[^1].Id;
            }
            return !_finished;
        }
    }
}
