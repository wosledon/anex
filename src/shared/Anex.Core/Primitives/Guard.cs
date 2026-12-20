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

using System.Collections;

namespace Anex.Core.Primitives;

public static class Guard
{
    public static T NotNull<T>(T? value, string parameterName) where T : class =>
        value ?? throw new ArgumentNullException(parameterName);

    public static string NotNullOrWhiteSpace(string? value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Value cannot be null or whitespace.", parameterName);
        }

        return value;
    }

    public static string NotNullOrEmpty(string? value, string parameterName)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentException("Value cannot be null or empty.", parameterName);
        }

        return value;
    }

    public static IEnumerable<T> NotNullOrEmpty<T>(IEnumerable<T>? value, string parameterName)
    {
        if (value is null)
        {
            throw new ArgumentNullException(parameterName);
        }

        var items = value.ToArray();
        if (items.Length == 0)
        {
            throw new ArgumentException("Collection cannot be empty.", parameterName);
        }

        return items;
    }

    public static T InRange<T>(T value, T minimum, T maximum, string parameterName) where T : IComparable<T>
    {
        if (value.CompareTo(minimum) < 0 || value.CompareTo(maximum) > 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, $"Value must be between {minimum} and {maximum}.");
        }

        return value;
    }

    public static T Against<T>(T value, Func<T, bool> predicate, string parameterName, string message)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return predicate(value) ? value : throw new ArgumentException(message, parameterName);
    }

    public static void True(bool condition, string message)
    {
        if (!condition)
        {
            throw new ArgumentException(message);
        }
    }

    public static void IsNotEmpty(IEnumerable value, string parameterName)
    {
        ArgumentNullException.ThrowIfNull(value);
        var enumerator = value.GetEnumerator();
        try
        {
            if (!enumerator.MoveNext())
            {
                throw new ArgumentException("Collection cannot be empty.", parameterName);
            }
        }
        finally
        {
            (enumerator as IDisposable)?.Dispose();
        }
    }
}
