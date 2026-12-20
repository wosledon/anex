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

namespace Anex.Core.Primitives;

public interface IClock
{
    DateTimeOffset UtcNow { get; }

    DateOnly Today => new(UtcNow.Year, UtcNow.Month, UtcNow.Day);
}

public sealed class SystemClock : IClock
{
    public static readonly SystemClock Instance = new();

    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class TestClock : IClock
{
    private DateTimeOffset _utcNow;

    public TestClock(DateTimeOffset? utcNow = null)
    {
        _utcNow = utcNow ?? new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    }

    public DateTimeOffset UtcNow => _utcNow;

    public DateOnly Today => new(_utcNow.Year, _utcNow.Month, _utcNow.Day);

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow.ToUniversalTime();

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "A test clock can only advance forward.");
        }

        _utcNow = _utcNow.Add(duration);
    }

    public void Freeze(DateTimeOffset utcNow) => SetUtcNow(utcNow);
}
