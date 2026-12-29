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
public partial class _20261229073028_LinkCallDetailsToUsageReservationsPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ReservationId",
            table: "CallDetails",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_CallDetails_ReservationId",
            table: "CallDetails",
            column: "ReservationId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_CallDetails_ReservationId",
            table: "CallDetails");

        migrationBuilder.DropColumn(
            name: "ReservationId",
            table: "CallDetails");
    }
}
