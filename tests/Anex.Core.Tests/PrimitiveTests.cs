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

using Anex.Core.Primitives;

namespace Anex.Core.Tests;

public sealed class PrimitiveTests
{
    [Fact]
    public void TraceId_New_IsCanonicalAndUnique()
    {
        var first = TraceId.New();
        var second = TraceId.New();

        Assert.True(first.IsValid);
        Assert.Equal(26, first.Value.Length);
        Assert.Equal(first.Value.ToUpperInvariant(), first.Value);
        Assert.NotEqual(first, second);
        Assert.Equal(first, TraceId.Parse(first.ToString()));
    }

    [Fact]
    public void TraceId_Parse_AcceptsLowercaseAndRejectsInvalidValues()
    {
        var traceId = TraceId.New();

        Assert.True(TraceId.TryParse(traceId.ToString().ToLowerInvariant(), out var parsed));
        Assert.Equal(traceId, parsed);
        Assert.False(TraceId.TryParse("01ARZ3", out _));
        Assert.False(TraceId.TryParse("01ARZ3NDEKTSV4RRFFQ69G5FAI", out _));
        Assert.False(TraceId.TryParse("81ARZ3NDEKTSV4RRFFQ69G5FAZ", out _));
        Assert.Throws<FormatException>(() => TraceId.Parse("invalid"));
    }

    [Fact]
    public void ApiVersion_ParsesSupportedFormsAndCompares()
    {
        Assert.Equal(ApiVersion.V1, ApiVersion.Parse("v1"));
        Assert.Equal(ApiVersion.V1, ApiVersion.Parse("1.0"));
        Assert.Equal("v1", ApiVersion.V1.PathSegment);
        Assert.True(ApiVersion.Parse("2.1") > ApiVersion.V1);
        Assert.False(ApiVersion.TryParse("v1.2.3", out _));
        Assert.False(ApiVersion.TryParse("v-1", out _));
    }

    [Fact]
    public void Result_MapsSuccessAndPreservesFailure()
    {
        var success = Result.Success(4).Map(value => value * 2);
        var error = ResultError.NotFound("missing", "Missing item");
        var failure = Result.Failure<int>(error);

        Assert.True(success.IsSuccess);
        Assert.Equal(8, success.Value);
        Assert.True(failure.IsFailure);
        Assert.Same(error, failure.Error);
        Assert.Equal(0, failure.ValueOr(0));
        Assert.Same(error, failure.Map(value => value + 1).Error);
        Assert.True(failure.ToResult().IsFailure);
    }

    [Fact]
    public void TestClock_CanBeFrozenAndAdvanced()
    {
        var start = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var clock = new TestClock(start);

        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(start.AddMinutes(2), clock.UtcNow);
        Assert.Equal(new DateOnly(2026, 1, 2), clock.Today);
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(TimeSpan.FromSeconds(-1)));
    }
}
