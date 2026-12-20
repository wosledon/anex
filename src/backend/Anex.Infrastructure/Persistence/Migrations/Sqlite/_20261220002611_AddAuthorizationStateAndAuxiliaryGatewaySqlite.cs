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
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anex.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261220002611_AddAuthorizationStateAndAuxiliaryGatewaySqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "StateValue",
            table: "AuthorizationRequests",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Batches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OwnerSubjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "TEXT", nullable: true),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                UpstreamBatchId = table.Column<string>(type: "TEXT", nullable: false),
                InputFileId = table.Column<Guid>(type: "TEXT", nullable: false),
                Endpoint = table.Column<string>(type: "TEXT", nullable: false),
                CompletionWindow = table.Column<string>(type: "TEXT", nullable: false),
                MetadataJson = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                CompletedRequests = table.Column<int>(type: "INTEGER", nullable: false),
                FailedRequests = table.Column<int>(type: "INTEGER", nullable: false),
                TotalRequests = table.Column<int>(type: "INTEGER", nullable: false),
                OutputFileId = table.Column<string>(type: "TEXT", nullable: true),
                ErrorFileId = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                CompletedAt = table.Column<long>(type: "INTEGER", nullable: true),
                FailedAt = table.Column<long>(type: "INTEGER", nullable: true),
                CancelledAt = table.Column<long>(type: "INTEGER", nullable: true),
                ExpiresAt = table.Column<long>(type: "INTEGER", nullable: true),
                LastObservedAt = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Batches", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Files",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OwnerSubjectId = table.Column<Guid>(type: "TEXT", nullable: false),
                EmployeeId = table.Column<Guid>(type: "TEXT", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "TEXT", nullable: true),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                SupplierId = table.Column<Guid>(type: "TEXT", nullable: false),
                SupplierFileId = table.Column<string>(type: "TEXT", nullable: false),
                FileName = table.Column<string>(type: "TEXT", nullable: false),
                ContentType = table.Column<string>(type: "TEXT", nullable: false),
                ContentLength = table.Column<long>(type: "INTEGER", nullable: false),
                ContentSha256 = table.Column<string>(type: "TEXT", nullable: false),
                Purpose = table.Column<string>(type: "TEXT", nullable: false),
                MetadataJson = table.Column<string>(type: "TEXT", nullable: false),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                StatusDetails = table.Column<string>(type: "TEXT", nullable: true),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                ExpiresAt = table.Column<long>(type: "INTEGER", nullable: true),
                DeletedAt = table.Column<long>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Files", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Batches_EmployeeId_CreatedAt",
            table: "Batches",
            columns: new[] { "EmployeeId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Batches_OrganizationId_CreatedAt",
            table: "Batches",
            columns: new[] { "OrganizationId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Batches_Status",
            table: "Batches",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_Batches_SupplierId_UpstreamBatchId",
            table: "Batches",
            columns: new[] { "SupplierId", "UpstreamBatchId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Batches_WorkloadIdentityId_CreatedAt",
            table: "Batches",
            columns: new[] { "WorkloadIdentityId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Files_ContentSha256",
            table: "Files",
            column: "ContentSha256");

        migrationBuilder.CreateIndex(
            name: "IX_Files_EmployeeId_CreatedAt",
            table: "Files",
            columns: new[] { "EmployeeId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Files_OrganizationId_CreatedAt",
            table: "Files",
            columns: new[] { "OrganizationId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Files_Owner_Supplier_SupplierFileId",
            table: "Files",
            columns: new[] { "OwnerSubjectId", "SupplierId", "SupplierFileId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Files_WorkloadIdentityId_CreatedAt",
            table: "Files",
            columns: new[] { "WorkloadIdentityId", "CreatedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "Batches");

        migrationBuilder.DropTable(
            name: "Files");

        migrationBuilder.DropColumn(
            name: "StateValue",
            table: "AuthorizationRequests");
    }
}
