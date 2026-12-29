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
public partial class _20261225071409_AddUsageReservationsSqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Reserved",
            table: "QuotaUsages",
            type: "TEXT",
            nullable: false,
            defaultValue: "0");

        migrationBuilder.AddColumn<string>(
            name: "ReservedAmount",
            table: "Budgets",
            type: "TEXT",
            nullable: false,
            defaultValue: "0");

        migrationBuilder.AddColumn<uint>(
            name: "RowVersion",
            table: "Budgets",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0u);

        migrationBuilder.CreateTable(
            name: "UsageReservations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                OrganizationId = table.Column<Guid>(type: "TEXT", nullable: false),
                TraceId = table.Column<string>(type: "TEXT", nullable: false),
                CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                ExpiresAt = table.Column<long>(type: "INTEGER", nullable: false),
                RateAt = table.Column<long>(type: "INTEGER", nullable: false),
                CompletedAt = table.Column<long>(type: "INTEGER", nullable: true),
                Status = table.Column<string>(type: "TEXT", nullable: false),
                AllocationsJson = table.Column<string>(type: "TEXT", nullable: false)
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
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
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
