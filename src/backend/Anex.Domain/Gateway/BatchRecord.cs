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

using System.Text.Json;

namespace Anex.Domain.Gateway;

public sealed class BatchRecord : AggregateRoot
{
    private static readonly string[] KnownStatuses =
        ["Validating", "InProgress", "Completed", "Failed", "Cancelling", "Cancelled", "Expired"];

    public BatchRecord(Guid id, Guid ownerSubjectId, Guid? employeeId, Guid? workloadIdentityId, Guid organizationId,
        Guid supplierId, string upstreamBatchId, Guid inputFileId, string endpoint, string completionWindow,
        string status, int totalRequests, string metadataJson, DateTimeOffset now) : base(id)
    {
        if (employeeId is null && workloadIdentityId is null)
        {
            throw new ArgumentException("A batch must have an employee or workload owner.");
        }

        if (!KnownStatuses.Contains(status, StringComparer.Ordinal))
        {
            throw new ArgumentException("The batch status is invalid.", nameof(status));
        }

        if (totalRequests < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalRequests));
        }

        OwnerSubjectId = ownerSubjectId;
        EmployeeId = employeeId;
        WorkloadIdentityId = workloadIdentityId;
        OrganizationId = organizationId;
        SupplierId = supplierId;
        UpstreamBatchId = Require(upstreamBatchId, nameof(upstreamBatchId));
        InputFileId = inputFileId;
        Endpoint = Require(endpoint, nameof(endpoint));
        CompletionWindow = Require(completionWindow, nameof(completionWindow));
        MetadataJson = ValidateMetadata(metadataJson);
        CreatedAt = now;
        Status = status;
        TotalRequests = totalRequests;
    }

    private BatchRecord() : base(Guid.NewGuid()) { }

    public Guid OwnerSubjectId { get; private set; }
    public Guid? EmployeeId { get; private set; }
    public Guid? WorkloadIdentityId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid SupplierId { get; private set; }
    public string UpstreamBatchId { get; private set; } = string.Empty;
    public Guid InputFileId { get; private set; }
    public string Endpoint { get; private set; } = string.Empty;
    public string CompletionWindow { get; private set; } = string.Empty;
    public string MetadataJson { get; private set; } = "{}";
    public string Status { get; private set; } = string.Empty;
    public int CompletedRequests { get; private set; }
    public int FailedRequests { get; private set; }
    public int TotalRequests { get; private set; }
    public string? OutputFileId { get; private set; }
    public string? ErrorFileId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public DateTimeOffset? FailedAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset LastObservedAt { get; private set; }

    public void UpdateStatus(string status, int completedRequests, int failedRequests, int totalRequests,
        string? outputFileId, string? errorFileId, DateTimeOffset? completedAt, DateTimeOffset? failedAt,
        DateTimeOffset? cancelledAt, DateTimeOffset? expiresAt, DateTimeOffset observedAt)
    {
        if (!KnownStatuses.Contains(status, StringComparer.Ordinal))
        {
            throw new ArgumentException("The batch status is invalid.", nameof(status));
        }

        if (completedRequests < 0 || failedRequests < 0 || totalRequests < 0 ||
            completedRequests + failedRequests > totalRequests)
        {
            throw new ArgumentException("Batch request counts are invalid.");
        }

        Status = status;
        CompletedRequests = completedRequests;
        FailedRequests = failedRequests;
        TotalRequests = totalRequests;
        OutputFileId = TrimNullable(outputFileId);
        ErrorFileId = TrimNullable(errorFileId);
        CompletedAt = completedAt;
        FailedAt = failedAt;
        CancelledAt = cancelledAt;
        ExpiresAt = expiresAt;
        LastObservedAt = observedAt;
    }

    private static string ValidateMetadata(string metadataJson)
    {
        try
        {
            using var document = JsonDocument.Parse(metadataJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Batch metadata must be a JSON object.", nameof(metadataJson));
            }

            var forbidden = new[] { "authorization", "accessToken", "refreshToken", "password", "credential", "rawPrompt", "rawResponse" };
            if (document.RootElement.EnumerateObject().Any(p => forbidden.Contains(p.Name, StringComparer.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("Batch metadata must not contain credentials or raw model content.", nameof(metadataJson));
            }
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("Batch metadata must be valid JSON.", nameof(metadataJson), exception);
        }

        return metadataJson;
    }

    private static string Require(string value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 500)
        {
            throw new ArgumentException($"{parameter} is required and must not exceed 500 characters.", parameter);
        }

        return value.Trim();
    }

    private static string? TrimNullable(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
