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

namespace Anex.Domain.Security;

public sealed class SecurityPolicy : AggregateRoot
{
    public SecurityPolicy(Guid id, string name, Guid? organizationId, int securityContextRetentionDays,
        int auditRetentionDays, DateTimeOffset now) : base(id)
    {
        Name = name;
        OrganizationId = organizationId;
        SecurityContextRetentionDays = securityContextRetentionDays;
        AuditRetentionDays = auditRetentionDays;
        RecordRawContent = false;
        Enabled = true;
        UpdatedAt = now;
    }

    private SecurityPolicy() : base(Guid.NewGuid()) { }

    public string Name { get; private set; } = string.Empty;
    public Guid? OrganizationId { get; private set; }
    public bool Enabled { get; private set; } = true;
    public bool ZeroDataRetention { get; private set; }
    public bool RecordRawContent { get; private set; }
    public int SecurityContextRetentionDays { get; private set; }
    public int AuditRetentionDays { get; private set; }
    public bool DetectSensitiveData { get; private set; } = true;
    public bool DetectPromptInjection { get; private set; } = true;
    public bool ValidateToolParameters { get; private set; } = true;
    public bool ValidateOutputCompliance { get; private set; } = true;
    public DataClassification MaximumEgressClassification { get; private set; } = DataClassification.Sensitive;
    public string? AllowedSupplierIdsJson { get; private set; }
    public string? ClassificationRulesJson { get; private set; }
    public string? SupplierPoliciesJson { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Configure(bool zeroDataRetention, bool recordRawContent, int securityContextRetentionDays,
        int auditRetentionDays, DataClassification maximumEgressClassification, string? allowedSupplierIdsJson,
        DateTimeOffset now)
    {
        ZeroDataRetention = zeroDataRetention;
        RecordRawContent = !zeroDataRetention && recordRawContent;
        SecurityContextRetentionDays = Math.Max(0, securityContextRetentionDays);
        AuditRetentionDays = Math.Max(0, auditRetentionDays);
        MaximumEgressClassification = maximumEgressClassification;
        AllowedSupplierIdsJson = allowedSupplierIdsJson;
        UpdatedAt = now;
        Raise(new SecurityPolicyChangedEvent(Id, now));
    }

    public bool MayRetainContent =>
        Enabled && RecordRawContent && !ZeroDataRetention;

    public bool MayEgress(DataClassification classification, Guid supplierId)
    {
        if (!Enabled || classification > MaximumEgressClassification)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(AllowedSupplierIdsJson))
        {
            return true;
        }

        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(AllowedSupplierIdsJson);
            return document.RootElement.EnumerateArray()
                .Any(e => Guid.TryParse(e.GetString(), out var id) && id == supplierId);
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    public DateTimeOffset? ContextExpiry(DateTimeOffset occurredAt) =>
        ZeroDataRetention ? occurredAt : occurredAt.AddDays(SecurityContextRetentionDays);
}

public sealed class SecurityEvent : AggregateRoot
{
    public SecurityEvent(Guid id, string eventType, SecurityRisk risk, Guid? employeeId, Guid? workloadIdentityId,
        Guid organizationId, string traceId, DateTimeOffset occurredAt) : base(id)
    {
        EventType = eventType;
        Risk = risk;
        EmployeeId = employeeId;
        WorkloadIdentityId = workloadIdentityId;
        OrganizationId = organizationId;
        TraceId = traceId;
        OccurredAt = occurredAt;
        Status = "Open";
    }

    private SecurityEvent() : base(Guid.NewGuid()) { }

    public string EventType { get; private set; } = string.Empty;
    public SecurityRisk Risk { get; private set; }
    public Guid? EmployeeId { get; private set; }
    public Guid? WorkloadIdentityId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string TraceId { get; private set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; private set; }
    public string Status { get; private set; } = string.Empty;
    public string? PolicyId { get; private set; }
    public string? MetadataHash { get; private set; }
    public string? ContextReference { get; private set; }
    public string? AssignedTo { get; private set; }
    public string? Resolution { get; private set; }
    public DateTimeOffset? RetainUntil { get; private set; }
    public bool LegalHold { get; set; }

    public void SetPolicy(string policyId) => PolicyId = policyId;

    public void SetContext(string? contextReference, string? metadataHash, DateTimeOffset? retainUntil)
    {
        ContextReference = contextReference;
        MetadataHash = metadataHash;
        RetainUntil = retainUntil;
    }

    public void Resolve(string resolution, string assignedTo, DateTimeOffset now)
    {
        Resolution = resolution;
        AssignedTo = assignedTo;
        Status = "Resolved";
        RetainUntil ??= now.AddDays(30);
    }

    public bool CanDelete(DateTimeOffset now) =>
        !LegalHold && RetainUntil is { } retainUntil && now >= retainUntil;
}

public sealed record SecurityPolicyChangedEvent(Guid PolicyId, DateTimeOffset OccurredAt) : DomainEventBase(Guid.NewGuid(), OccurredAt);
