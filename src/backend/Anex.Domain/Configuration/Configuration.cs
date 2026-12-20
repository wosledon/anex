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

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Anex.Domain.Configuration;

public sealed class ConfigVersion : AggregateRoot
{
    public ConfigVersion(Guid id, int version, string snapshotJson, string createdBy,
        RunMode runMode, DateTimeOffset now) : base(id)
    {
        Version = RequirePositive(version, nameof(version));
        SnapshotJson = ValidateJson(snapshotJson);
        CreatedBy = createdBy;
        RunMode = runMode;
        CreatedAt = now;
        Status = ConfigStatus.Draft;
        ContentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SnapshotJson)));
    }

    private ConfigVersion() : base(Guid.NewGuid()) { }

    public int Version { get; private set; }
    public string SnapshotJson { get; private set; } = "{}";
    public string ContentHash { get; private set; } = string.Empty;
    public string CreatedBy { get; private set; } = string.Empty;
    public RunMode RunMode { get; private set; }
    public ConfigStatus Status { get; private set; }
    public string? ValidationSummary { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    public void MarkValidated(string summary)
    {
        ValidationSummary = summary;
        Status = ConfigStatus.Validated;
    }

    public void Publish(DateTimeOffset now)
    {
        if (Status != ConfigStatus.Validated)
        {
            throw new InvalidOperationException("Only validated configurations can be published.");
        }

        Status = ConfigStatus.Published;
        PublishedAt = now;
    }

    public void RestorePublished(DateTimeOffset now)
    {
        Status = ConfigStatus.Published;
        PublishedAt = now;
    }

    public string DiffAgainst(ConfigVersion other)
    {
        using var left = JsonDocument.Parse(SnapshotJson);
        using var right = JsonDocument.Parse(other.SnapshotJson);
        var differences = new List<object>();
        Compare(left.RootElement, right.RootElement, "$", differences);
        return JsonSerializer.Serialize(differences);
    }

    private static void Compare(JsonElement left, JsonElement right, string path, List<object> differences)
    {
        if (left.ValueKind == JsonValueKind.Object && right.ValueKind == JsonValueKind.Object)
        {
            var names = left.EnumerateObject().Select(p => p.Name)
                .Union(right.EnumerateObject().Select(p => p.Name)).ToArray();
            foreach (var name in names)
            {
                left.TryGetProperty(name, out var l);
                right.TryGetProperty(name, out var r);
                Compare(l, r, $"{path}.{name}", differences);
            }
        }
        else if (left.ValueKind != right.ValueKind || left.GetRawText() != right.GetRawText())
        {
            differences.Add(new { path, before = left.ToString(), after = right.ToString() });
        }
    }

    private static string ValidateJson(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Configuration snapshot must be a JSON object.", nameof(json));
            }
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Configuration snapshot must be valid JSON.", nameof(json), exception);
        }

        return json;
    }

    private static int RequirePositive(int value, string parameter) =>
        value <= 0 ? throw new ArgumentOutOfRangeException(parameter) : value;
}

public sealed class ConfigRelease : AggregateRoot
{
    public ConfigRelease(Guid id, Guid configVersionId, string releaseType, string scopeJson,
        string confirmationToken, string createdBy, DateTimeOffset now) : base(id)
    {
        ConfigVersionId = configVersionId;
        ReleaseType = releaseType;
        ScopeJson = scopeJson;
        ConfirmationTokenHash = Hash(confirmationToken);
        CreatedBy = createdBy;
        CreatedAt = now;
        Status = ConfigStatus.Draft;
    }

    private ConfigRelease() : base(Guid.NewGuid()) { }

    public Guid ConfigVersionId { get; private set; }
    public ConfigVersion? ConfigVersion { get; private set; }
    public string ReleaseType { get; private set; } = string.Empty;
    public string ScopeJson { get; private set; } = "{}";
    public string ConfirmationTokenHash { get; private set; } = string.Empty;
    public string CreatedBy { get; private set; } = string.Empty;
    public string? ConfirmedBy { get; private set; }
    public int? RollbackTargetVersion { get; set; }
    public ConfigStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }

    public void Confirm(string confirmationToken, string actorId, DateTimeOffset now)
    {
        if (!string.Equals(Hash(confirmationToken), ConfirmationTokenHash, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The release confirmation token is invalid.");
        }

        ConfirmedBy = actorId;
        Status = ConfigStatus.Published;
        CompletedAt = now;
    }

    public void Rollback(int targetVersion, Guid actorId, DateTimeOffset now)
    {
        RollbackTargetVersion = targetVersion;
        ConfirmedBy = actorId.ToString();
        Status = ConfigStatus.RolledBack;
        CompletedAt = now;
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}

public sealed class SystemSetting : AggregateRoot
{
    public SystemSetting() : base(Guid.NewGuid()) { }

    public string Key { get; set; } = string.Empty;
    public string ValueJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAt { get; set; }
    public string UpdatedBy { get; set; } = string.Empty;
}
