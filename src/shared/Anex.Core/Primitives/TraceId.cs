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

using System.Security.Cryptography;

namespace Anex.Core.Primitives;

public readonly record struct TraceId : IEquatable<TraceId>, IComparable<TraceId>, IComparable
{
    private const int Length = 26;
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const long UnixEpochMilliseconds = 62_135_596_800_000L;
    private readonly string? _value;

    private TraceId(string value) => _value = value;

    public string Value => _value ?? throw new InvalidOperationException("The trace ID has not been initialized.");

    public static TraceId New()
    {
        var bytes = new byte[16];
        RandomNumberGenerator.Fill(bytes);

        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - UnixEpochMilliseconds;
        bytes[0] = (byte)(timestamp >> 40);
        bytes[1] = (byte)(timestamp >> 32);
        bytes[2] = (byte)(timestamp >> 24);
        bytes[3] = (byte)(timestamp >> 16);
        bytes[4] = (byte)(timestamp >> 8);
        bytes[5] = (byte)timestamp;

        return new TraceId(Encode(bytes));
    }

    public static TraceId Parse(string value)
    {
        if (!TryParse(value, out var traceId))
        {
            throw new FormatException("A trace ID must be a 26-character Crockford Base32 ULID.");
        }

        return traceId;
    }

    public static bool TryParse(string? value, out TraceId traceId)
    {
        traceId = default;
        if (value is null || value.Length != Length || value[0] > '7')
        {
            return false;
        }

        var upper = value.ToUpperInvariant();
        foreach (var character in upper)
        {
            if (Alphabet.IndexOf(character) < 0)
            {
                return false;
            }
        }

        traceId = new TraceId(upper);
        return true;
    }

    public bool IsValid => _value is not null;

    public int CompareTo(TraceId other) => StringComparer.Ordinal.Compare(Value, other.Value);

    int IComparable.CompareTo(object? obj)
    {
        if (obj is null)
        {
            return 1;
        }

        return obj is TraceId other ? CompareTo(other) : throw new ArgumentException("Object must be a TraceId.", nameof(obj));
    }

    public override string ToString() => IsValid ? Value : string.Empty;

    private static string Encode(ReadOnlySpan<byte> bytes)
    {
        Span<char> buffer = stackalloc char[Length];
        for (var output = 0; output < Length; output++)
        {
            var value = 0;
            for (var bit = 0; bit < 5; bit++)
            {
                var absoluteBit = output * 5 + bit;
                value <<= 1;
                if (absoluteBit < 2)
                {
                    continue;
                }

                var dataBit = absoluteBit - 2;
                var byteIndex = dataBit / 8;
                var bitIndex = 7 - dataBit % 8;
                value |= (bytes[byteIndex] >> bitIndex) & 1;
            }

            buffer[output] = Alphabet[value];
        }

        return new string(buffer);
    }
}
