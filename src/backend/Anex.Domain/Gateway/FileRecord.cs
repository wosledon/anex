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

public sealed class FileRecord : AggregateRoot
{
    public FileRecord(Guid id, Guid ownerSubjectId, Guid? employeeId, Guid? workloadIdentityId, Guid organizationId,
        Guid supplierId, string supplierFileId, string fileName, string contentType, long contentLength,
        string contentSha256, string purpose, string metadataJson, DateTimeOffset now) : base(id)
    {
        if (employeeId is null && workloadIdentityId is null)
        {
            throw new ArgumentException("A file must have an employee or workload owner.");
        }

        FileName = Require(fileName, nameof(fileName), 255);
        ContentType = Require(contentType, nameof(ContentType), 255);
        if (contentLength < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(contentLength));
        }

        ContentSha256 = ValidateHash(contentSha256);
        Purpose = Require(purpose, nameof(Purpose), 100);
        MetadataJson = ValidateMetadata(metadataJson);
        OwnerSubjectId = ownerSubjectId;
        EmployeeId = employeeId;
        WorkloadIdentityId = workloadIdentityId;
        OrganizationId = organizationId;
        SupplierId = supplierId;
        SupplierFileId = Require(supplierFileId, nameof(SupplierFileId), 255);
        ContentLength = contentLength;
        CreatedAt = now;
        Status = "Pending";
    }

    private FileRecord() : base(Guid.NewGuid()) { }

    public static FileRecord ReferenceSupplierFile(Guid id, Guid ownerSubjectId, Guid? employeeId,
        Guid? workloadIdentityId, Guid organizationId, Guid supplierId, string supplierFileId, string purpose,
        DateTimeOffset now)
    {
        var file = new FileRecord
        {
            Id = id,
            OwnerSubjectId = ownerSubjectId,
            EmployeeId = employeeId,
            WorkloadIdentityId = workloadIdentityId,
            OrganizationId = organizationId,
            SupplierId = supplierId,
            SupplierFileId = Require(supplierFileId, nameof(supplierFileId), 255),
            FileName = purpose == "batch_error" ? "batch-errors.jsonl" : "batch-results.jsonl",
            ContentType = "application/jsonl",
            ContentLength = 0,
            ContentSha256 = "unavailable",
            Purpose = Require(purpose, nameof(purpose), 100),
            MetadataJson = "{}",
            Status = "Processed",
            StatusDetails = "Content remains at the supplier; the content hash is unavailable.",
            CreatedAt = now
        };
        return file;
    }

    public Guid OwnerSubjectId { get; private set; }
    public Guid? EmployeeId { get; private set; }
    public Guid? WorkloadIdentityId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public Guid SupplierId { get; private set; }
    public string SupplierFileId { get; private set; } = string.Empty;
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long ContentLength { get; private set; }
    public string ContentSha256 { get; private set; } = string.Empty;
    public string Purpose { get; private set; } = string.Empty;
    public string MetadataJson { get; private set; } = "{}";
    public string Status { get; private set; } = string.Empty;
    public string? StatusDetails { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? DeletedAt { get; private set; }

    public void MarkProcessing()
    {
        if (Status != "Pending")
        {
            throw new InvalidOperationException("Only pending files can enter processing.");
        }

        Status = "Processing";
    }

    public void MarkProcessed(DateTimeOffset? expiresAt)
    {
        if (Status is "Deleted" or "Expired")
        {
            throw new InvalidOperationException("A deleted or expired file cannot be processed.");
        }

        Status = "Processed";
        StatusDetails = null;
        ExpiresAt = expiresAt;
    }

    public void MarkFailed(string details)
    {
        Status = "Failed";
        StatusDetails = Require(details, nameof(details), 500);
    }

    public void MarkDeleted(DateTimeOffset now)
    {
        Status = "Deleted";
        DeletedAt = now;
    }

    private static string ValidateHash(string hash)
    {
        if (hash.Length != 64 || hash.Any(c => !Uri.IsHexDigit(c)))
        {
            throw new ArgumentException("The content SHA-256 hash must be 64 hexadecimal characters.", nameof(hash));
        }

        return hash.ToLowerInvariant();
    }

    private static string ValidateMetadata(string metadataJson)
    {
        try
        {
            using var document = JsonDocument.Parse(metadataJson);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("File metadata must be a JSON object.", nameof(metadataJson));
            }

            var forbidden = new[] { "authorization", "accessToken", "refreshToken", "password", "credential", "rawPrompt", "rawResponse" };
            if (document.RootElement.EnumerateObject().Any(p => forbidden.Contains(p.Name, StringComparer.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("File metadata must not contain credentials or raw model content.", nameof(metadataJson));
            }
        }
        catch (JsonException exception)
        {
            throw new ArgumentException("File metadata must be valid JSON.", nameof(metadataJson), exception);
        }

        return metadataJson;
    }

    private static string Require(string value, string parameter, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > maximumLength)
        {
            throw new ArgumentException($"{parameter} is required and must not exceed {maximumLength} characters.", parameter);
        }

        return value.Trim();
    }
}
