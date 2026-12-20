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

namespace Anex.Domain.Security;

public sealed class AuditLog : AggregateRoot
{
    public AuditLog(Guid id, string action, string resourceType, string resourceId, string actorId,
        string result, string traceId, DateTimeOffset occurredAt, string? previousHash,
        string metadataJson = "{}", string category = "Management") : base(id)
    {
        Action = action;
        ResourceType = resourceType;
        ResourceId = resourceId;
        ActorId = actorId;
        Result = result;
        TraceId = traceId;
        OccurredAt = occurredAt.ToUniversalTime();
        PreviousHash = previousHash;
        MetadataJson = ValidateMetadata(metadataJson);
        Category = category;
        Checksum = CalculateChecksum(this, previousHash);
    }

    private AuditLog() : base(Guid.NewGuid()) { }

    public string Action { get; private set; } = string.Empty;
    public string ResourceType { get; private set; } = string.Empty;
    public string ResourceId { get; private set; } = string.Empty;
    public string ActorId { get; private set; } = string.Empty;
    public string Result { get; private set; } = string.Empty;
    public string TraceId { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string? OrganizationId { get; set; }
    public string MetadataJson { get; private set; } = "{}";
    public DateTimeOffset OccurredAt { get; private set; }
    public string? PreviousHash { get; private set; }
    public string Checksum { get; private set; } = string.Empty;
    public DateTimeOffset? RetainUntil { get; set; }
    public bool LegalHold { get; set; }

    public void SetOrganization(string? organizationId)
    {
        OrganizationId = organizationId;
        Checksum = CalculateChecksum(this, PreviousHash);
    }

    public bool VerifyIntegrity() => Checksum == CalculateChecksum(this, PreviousHash);

    public bool CanDelete(DateTimeOffset now) =>
        !LegalHold && (RetainUntil is null || now >= RetainUntil);

    public static string CalculateChecksum(AuditLog log, string? previousHash)
    {
        var canonical = string.Join("|", log.Action, log.ResourceType, log.ResourceId, log.ActorId,
            log.Result, log.TraceId, log.Category, log.OrganizationId, log.MetadataJson,
            log.OccurredAt.ToString("O"), previousHash ?? string.Empty);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }

    private static string ValidateMetadata(string metadataJson)
    {
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(metadataJson);
            if (document.RootElement.ValueKind != System.Text.Json.JsonValueKind.Object)
            {
                throw new ArgumentException("Audit metadata must be a JSON object.", nameof(metadataJson));
            }

            var forbidden = new[] { "token", "secret", "password", "credential", "authorization", "rawPrompt", "rawResponse" };
            if (document.RootElement.EnumerateObject().Any(p => forbidden.Contains(p.Name, StringComparer.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("Audit metadata cannot contain secrets or raw content.", nameof(metadataJson));
            }
        }
        catch (System.Text.Json.JsonException exception)
        {
            throw new ArgumentException("Audit metadata must be valid JSON.", nameof(metadataJson), exception);
        }

        return metadataJson;
    }
}
