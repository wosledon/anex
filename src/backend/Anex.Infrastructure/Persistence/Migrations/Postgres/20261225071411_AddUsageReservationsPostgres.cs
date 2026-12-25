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
public partial class _20261225071411_AddUsageReservationsPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "Reserved",
            table: "QuotaUsages",
            type: "numeric",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "ReservedAmount",
            table: "Budgets",
            type: "numeric",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<long>(
            name: "RowVersion",
            table: "Budgets",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.CreateTable(
            name: "UsageReservations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                TraceId = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RateAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Status = table.Column<string>(type: "text", nullable: false),
                AllocationsJson = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UsageReservations", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_UsageReservations_Status_ExpiresAt",
            table: "UsageReservations",
            columns: new[] { "Status", "ExpiresAt" });

        migrationBuilder.CreateIndex(
            name: "IX_UsageReservations_TraceId",
            table: "UsageReservations",
            column: "TraceId");

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION "anex_set_budget_row_version"() RETURNS trigger AS $function$
            BEGIN
                NEW."RowVersion" := OLD."RowVersion" + 1;
                RETURN NEW;
            END;
            $function$ LANGUAGE plpgsql;
            CREATE TRIGGER "TR_Budgets_RowVersion" BEFORE UPDATE ON "Budgets"
            FOR EACH ROW EXECUTE FUNCTION "anex_set_budget_row_version"();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER "TR_Budgets_RowVersion" ON "Budgets";
            DROP FUNCTION "anex_set_budget_row_version"();
            """);

        migrationBuilder.DropTable(
            name: "UsageReservations");

        migrationBuilder.DropColumn(
            name: "Reserved",
            table: "QuotaUsages");

        migrationBuilder.DropColumn(
            name: "ReservedAmount",
            table: "Budgets");

        migrationBuilder.DropColumn(
            name: "RowVersion",
            table: "Budgets");
    }
}
