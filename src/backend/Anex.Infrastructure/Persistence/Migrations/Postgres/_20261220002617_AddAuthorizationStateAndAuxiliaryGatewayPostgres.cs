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

namespace Anex.Infrastructure.Persistence.Migrations.Postgres;

/// <inheritdoc />
public partial class _20261220002617_AddAuthorizationStateAndAuxiliaryGatewayPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "StateValue",
            table: "AuthorizationRequests",
            type: "text",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "Batches",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerSubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                UpstreamBatchId = table.Column<string>(type: "text", nullable: false),
                InputFileId = table.Column<Guid>(type: "uuid", nullable: false),
                Endpoint = table.Column<string>(type: "text", nullable: false),
                CompletionWindow = table.Column<string>(type: "text", nullable: false),
                MetadataJson = table.Column<string>(type: "jsonb", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                CompletedRequests = table.Column<int>(type: "integer", nullable: false),
                FailedRequests = table.Column<int>(type: "integer", nullable: false),
                TotalRequests = table.Column<int>(type: "integer", nullable: false),
                OutputFileId = table.Column<string>(type: "text", nullable: true),
                ErrorFileId = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FailedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LastObservedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Batches", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Files",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerSubjectId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: true),
                WorkloadIdentityId = table.Column<Guid>(type: "uuid", nullable: true),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                SupplierId = table.Column<Guid>(type: "uuid", nullable: false),
                SupplierFileId = table.Column<string>(type: "text", nullable: false),
                FileName = table.Column<string>(type: "text", nullable: false),
                ContentType = table.Column<string>(type: "text", nullable: false),
                ContentLength = table.Column<long>(type: "bigint", nullable: false),
                ContentSha256 = table.Column<string>(type: "text", nullable: false),
                Purpose = table.Column<string>(type: "text", nullable: false),
                MetadataJson = table.Column<string>(type: "jsonb", nullable: false),
                Status = table.Column<string>(type: "text", nullable: false),
                StatusDetails = table.Column<string>(type: "text", nullable: true),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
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

        migrationBuilder.Sql("""
            CREATE FUNCTION "anex_set_quota_usage_row_version"() RETURNS trigger AS $function$
            BEGIN
                NEW."RowVersion" := OLD."RowVersion" + 1;
                RETURN NEW;
            END;
            $function$ LANGUAGE plpgsql;
            CREATE TRIGGER "TR_QuotaUsages_RowVersion" BEFORE UPDATE ON "QuotaUsages"
            FOR EACH ROW EXECUTE FUNCTION "anex_set_quota_usage_row_version"();
            """);

#pragma warning disable EF1002 // Partition names and ISO date bounds are generated constants.
        migrationBuilder.Sql("""
            CREATE TABLE "UsageEvents_backup" (LIKE "UsageEvents" INCLUDING DEFAULTS);
            INSERT INTO "UsageEvents_backup" SELECT * FROM "UsageEvents";
            DROP TABLE "UsageEvents" CASCADE;
            CREATE TABLE "UsageEvents" (LIKE "UsageEvents_backup" INCLUDING DEFAULTS) PARTITION BY RANGE ("OccurredAt");
            ALTER TABLE "UsageEvents" ADD CONSTRAINT "PK_UsageEvents" PRIMARY KEY ("Id", "OccurredAt");
            CREATE TABLE "AuditLogs_backup" (LIKE "AuditLogs" INCLUDING DEFAULTS);
            INSERT INTO "AuditLogs_backup" SELECT * FROM "AuditLogs";
            DROP TABLE "AuditLogs" CASCADE;
            CREATE TABLE "AuditLogs" (LIKE "AuditLogs_backup" INCLUDING DEFAULTS) PARTITION BY RANGE ("OccurredAt");
            ALTER TABLE "AuditLogs" ADD CONSTRAINT "PK_AuditLogs" PRIMARY KEY ("Id", "OccurredAt");
            DO $partitions$
            DECLARE
                month_index integer;
                start_date date;
                end_date date;
            BEGIN
                FOR month_index IN 0..23 LOOP
                    start_date := make_date(2026, 1, 1) + make_interval(months => month_index);
                    end_date := start_date + make_interval(months => 1);
                    EXECUTE format('CREATE TABLE %I PARTITION OF "UsageEvents" FOR VALUES FROM (%L) TO (%L)',
                        'UsageEvents_' || to_char(start_date, 'YYYY_MM'), start_date, end_date);
                    EXECUTE format('CREATE TABLE %I PARTITION OF "AuditLogs" FOR VALUES FROM (%L) TO (%L)',
                        'AuditLogs_' || to_char(start_date, 'YYYY_MM'), start_date, end_date);
                END LOOP;
            END;
            $partitions$;
            CREATE TABLE "UsageEvents_default" PARTITION OF "UsageEvents" DEFAULT;
            CREATE TABLE "AuditLogs_default" PARTITION OF "AuditLogs" DEFAULT;
            INSERT INTO "UsageEvents" SELECT * FROM "UsageEvents_backup";
            INSERT INTO "AuditLogs" SELECT * FROM "AuditLogs_backup";
            DROP TABLE "UsageEvents_backup";
            DROP TABLE "AuditLogs_backup";
            CREATE UNIQUE INDEX "UX_UsageEvents_Employee_Event_OccurredAt" ON "UsageEvents" ("OccurredAt", "EmployeeId", "EventId");
            CREATE INDEX "IX_UsageEvents_OrganizationId_OccurredAt" ON "UsageEvents" ("OrganizationId", "OccurredAt");
            CREATE INDEX "IX_UsageEvents_TraceId" ON "UsageEvents" ("TraceId");
            CREATE INDEX "IX_AuditLogs_OrganizationId_OccurredAt" ON "AuditLogs" ("OrganizationId", "OccurredAt");
            CREATE INDEX "IX_AuditLogs_TraceId" ON "AuditLogs" ("TraceId");
            """);
#pragma warning restore EF1002
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER "TR_QuotaUsages_RowVersion" ON "QuotaUsages";
            DROP FUNCTION "anex_set_quota_usage_row_version"();
            """);

#pragma warning disable EF1002 // Rollback SQL restores the pre-partition schema without user input.
        migrationBuilder.Sql("""
            CREATE TABLE "UsageEvents_rollback" (LIKE "UsageEvents" INCLUDING DEFAULTS);
            INSERT INTO "UsageEvents_rollback" SELECT * FROM "UsageEvents";
            DROP TABLE "UsageEvents" CASCADE;
            ALTER TABLE "UsageEvents_rollback" RENAME TO "UsageEvents";
            ALTER TABLE "UsageEvents" ADD CONSTRAINT "PK_UsageEvents" PRIMARY KEY ("Id");
            CREATE UNIQUE INDEX "IX_UsageEvents_EmployeeId_EventId" ON "UsageEvents" ("EmployeeId", "EventId");
            CREATE INDEX "IX_UsageEvents_OrganizationId_OccurredAt" ON "UsageEvents" ("OrganizationId", "OccurredAt");
            CREATE INDEX "IX_UsageEvents_TraceId" ON "UsageEvents" ("TraceId");
            CREATE TABLE "AuditLogs_rollback" (LIKE "AuditLogs" INCLUDING DEFAULTS);
            INSERT INTO "AuditLogs_rollback" SELECT * FROM "AuditLogs";
            DROP TABLE "AuditLogs" CASCADE;
            ALTER TABLE "AuditLogs_rollback" RENAME TO "AuditLogs";
            ALTER TABLE "AuditLogs" ADD CONSTRAINT "PK_AuditLogs" PRIMARY KEY ("Id");
            CREATE INDEX "IX_AuditLogs_OrganizationId_OccurredAt" ON "AuditLogs" ("OrganizationId", "OccurredAt");
            CREATE INDEX "IX_AuditLogs_TraceId" ON "AuditLogs" ("TraceId");
            """);
#pragma warning restore EF1002

        migrationBuilder.DropTable(
            name: "Batches");

        migrationBuilder.DropTable(
            name: "Files");

        migrationBuilder.DropColumn(
            name: "StateValue",
            table: "AuthorizationRequests");
    }
}
