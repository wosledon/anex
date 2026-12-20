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

public sealed record Pagination
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 50;
    public const int MaximumPageSize = 500;

    private int _page = DefaultPage;
    private int _pageSize = DefaultPageSize;

    public int Page
    {
        get => _page;
        init
        {
            if (value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Page numbers start at 1.");
            }

            _page = value;
        }
    }

    public int PageSize
    {
        get => _pageSize;
        init
        {
            if (value is < 1 or > MaximumPageSize)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"Page size must be between 1 and {MaximumPageSize}.");
            }

            _pageSize = value;
        }
    }

    public long Offset => (long)(Page - 1) * PageSize;

    public static Pagination Default => new();
}

public enum SortDirection
{
    Ascending,
    Descending
}

public sealed record SortField(string Name, SortDirection Direction = SortDirection.Ascending)
{
    public string Name { get; } = Guard.NotNullOrWhiteSpace(Name, nameof(Name));

    public SortField Descend() => this with { Direction = SortDirection.Descending };
}

public enum FilterOperator
{
    Equals,
    NotEquals,
    Contains,
    StartsWith,
    EndsWith,
    GreaterThan,
    GreaterThanOrEqual,
    LessThan,
    LessThanOrEqual,
    In,
    IsNull,
    IsNotNull
}

public sealed record FilterField(string Name, FilterOperator Operator, object? Value = null)
{
    public string Name { get; } = Guard.NotNullOrWhiteSpace(Name, nameof(Name));

    public FilterOperator Operator { get; init; } = Operator;

    public object? Value { get; init; } = Value;
}

public sealed record QueryOptions
{
    public Pagination Pagination { get; init; } = Pagination.Default;

    public IReadOnlyList<SortField> Sort { get; init; } = [];

    public IReadOnlyList<FilterField> Filter { get; init; } = [];
}

public sealed record Page<T>
{
    public Page(IReadOnlyList<T> items, int pageNumber, int pageSize, long totalCount)
    {
        Items = Guard.NotNull(items, nameof(items));
        PageNumber = Guard.InRange(pageNumber, 1, int.MaxValue, nameof(pageNumber));
        PageSize = Guard.InRange(pageSize, 1, int.MaxValue, nameof(pageSize));
        TotalCount = Guard.InRange(totalCount, 0, long.MaxValue, nameof(totalCount));
    }

    public Page(T[] items, int pageNumber, int pageSize, long totalCount)
        : this((IReadOnlyList<T>)items, pageNumber, pageSize, totalCount)
    {
    }

    public IReadOnlyList<T> Items { get; }

    public int PageNumber { get; }

    public int PageSize { get; }

    public long TotalCount { get; }

    public long TotalPages => TotalCount == 0 ? 0 : (TotalCount + PageSize - 1) / PageSize;

    public bool HasPrevious => PageNumber > 1;

    public bool HasNext => PageNumber < TotalPages;

    public static Page<T> Empty(int pageNumber = 1, int pageSize = Pagination.DefaultPageSize) =>
        new([], pageNumber, pageSize, 0);
}
