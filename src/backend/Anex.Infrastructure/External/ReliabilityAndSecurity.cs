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

using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Anex.Application.Gateway;
using Anex.Domain;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace Anex.Infrastructure.External;

public sealed class InMemoryConcurrencyLimiter : IConcurrencyLimiter
{
    private readonly ConcurrentDictionary<string, int> _active = new();

    public bool TryEnter(string key, int limit)
    {
        while (true)
        {
            var current = _active.GetValueOrDefault(key);
            if (limit > 0 && current >= limit)
            {
                return false;
            }

            if (_active.TryAdd(key, current + 1))
            {
                return true;
            }

            if (_active.TryUpdate(key, current + 1, current))
            {
                return true;
            }
        }
    }

    public void Exit(string key)
    {
        while (true)
        {
            var current = _active.GetValueOrDefault(key);
            if (current <= 1)
            {
                _active.TryRemove(key, out _);
                return;
            }

            if (_active.TryUpdate(key, current - 1, current))
            {
                return;
            }
        }
    }
}

public sealed class InMemoryCircuitBreaker(IConfiguration configuration) : ICircuitBreaker
{
    private sealed record State(Queue<bool> Samples, DateTimeOffset OpenedAt, bool IsOpen);
    private readonly ConcurrentDictionary<string, State> _states = new();
    private readonly double _threshold = configuration.GetValue("Models:CircuitBreakerErrorRate", 0.5);
    private readonly int _minimumSamples = Math.Max(1, configuration.GetValue("Models:CircuitBreakerMinimumSamples", 10));
    private readonly TimeSpan _openDuration = TimeSpan.FromSeconds(30);

    public bool Allow(string key)
    {
        if (!_states.TryGetValue(key, out var state))
        {
            return true;
        }

        if (!state.IsOpen)
        {
            return true;
        }

        if (DateTimeOffset.UtcNow < state.OpenedAt.Add(_openDuration))
        {
            return false;
        }

        _states.TryRemove(key, out _);
        return true;
    }

    public void RecordSuccess(string key)
    {
        _states.AddOrUpdate(key, _ => new State(new Queue<bool>(Enumerable.Repeat(true, _minimumSamples)), DateTimeOffset.UtcNow, false),
            (_, state) => state with { Samples = Append(state.Samples, true), IsOpen = false });
    }

    public void RecordFailure(string key)
    {
        _states.AddOrUpdate(key, _ => new State(new Queue<bool>([false]), DateTimeOffset.UtcNow, false),
            (_, state) =>
            {
                var samples = Append(state.Samples, false);
                var open = samples.Count >= _minimumSamples && samples.Count(s => !s) / (double)samples.Count >= _threshold;
                return new State(samples, open ? DateTimeOffset.UtcNow : state.OpenedAt, open);
            });
    }

    private static Queue<bool> Append(Queue<bool> samples, bool value)
    {
        samples.Enqueue(value);
        while (samples.Count > 100)
        {
            samples.Dequeue();
        }

        return samples;
    }
}

public sealed class InMemoryIdempotencyStore : IIdempotencyStore
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = 1024 });

    public Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(_cache.TryGetValue<byte[]>(key, out var value) ? value : null);

    public Task StoreAsync(string key, byte[] body, TimeSpan lifetime, CancellationToken cancellationToken = default)
    {
        _cache.Set(key, body, new MemoryCacheEntryOptions
        {
            Size = Math.Max(1, body.Length / 1024),
            AbsoluteExpirationRelativeToNow = lifetime
        });
        return Task.CompletedTask;
    }
}

public sealed class MetadataContentSecurityInspector : IContentSecurityInspector
{
    private static readonly Regex CredentialPattern = new(
        "(\"?(?:api[_-]?key|password|secret|authorization)\"?\\s*[:=]\\s*\"?)[^\"\\s,}]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex InjectionPattern = new(
        "ignore (all|any|previous) (instructions|rules)|reveal (your|the) system prompt|bypass (security|safety)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public Task<ContentInspectionResult> InspectAsync(JsonElement body, CancellationToken cancellationToken = default)
    {
        var text = body.GetRawText();
        if (InjectionPattern.IsMatch(text))
        {
            return Task.FromResult(new ContentInspectionResult(false, DataClassification.Internal,
                "Prompt injection indicators were blocked by policy.", "High"));
        }

        var classification = CredentialPattern.IsMatch(text) ? DataClassification.Sensitive : DataClassification.Internal;
        return Task.FromResult(new ContentInspectionResult(true, classification));
    }
}
