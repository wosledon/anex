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

public sealed class QueryPrimitiveTests
{
    [Fact]
    public void Pagination_ValidatesAndCalculatesMetadata()
    {
        var pagination = new Pagination { Page = 3, PageSize = 25 };
        var page = new Page<string>(["item"], pagination.Page, pagination.PageSize, 80);

        Assert.Equal(50, pagination.Offset);
        Assert.Equal(4, page.TotalPages);
        Assert.True(page.HasPrevious);
        Assert.True(page.HasNext);
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pagination { Page = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pagination { PageSize = 501 });
    }

    [Fact]
    public void QueryOptions_CarrySortingAndFiltering()
    {
        var sort = new SortField("createdAt").Descend();
        var filter = new FilterField("status", FilterOperator.Equals, "active");
        var options = new QueryOptions
        {
            Sort = [sort],
            Filter = [filter]
        };

        Assert.Equal(SortDirection.Descending, Assert.Single(options.Sort).Direction);
        Assert.Equal("active", Assert.Single(options.Filter).Value);
        Assert.Throws<ArgumentException>(() => new SortField(" "));
        Assert.Throws<ArgumentException>(() => new FilterField("", FilterOperator.Equals));
    }

    [Fact]
    public void Guard_RejectsInvalidInputs()
    {
        Assert.Equal("value", Guard.NotNullOrWhiteSpace("value", "value"));
        Assert.Throws<ArgumentNullException>(() => Guard.NotNull<string>(null!, "value"));
        Assert.Throws<ArgumentException>(() => Guard.NotNullOrWhiteSpace(" ", "value"));
        Assert.Equal(5, Guard.InRange(5, 1, 10, "value"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Guard.InRange(11, 1, 10, "value"));
    }
}
