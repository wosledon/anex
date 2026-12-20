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
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anex.Infrastructure.Persistence.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261220025207_AddSecurityConcurrencyScopesSqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "CustomPeriodEnd",
            table: "Quotas",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "CustomPeriodStart",
            table: "Quotas",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OrgNodeIdsJson",
            table: "NetworkAccessPolicies",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoleIdsJson",
            table: "NetworkAccessPolicies",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<uint>(
            name: "RowVersion",
            table: "AuthorizationRequests",
            type: "INTEGER",
            nullable: false,
            defaultValue: 0u);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CustomPeriodEnd",
            table: "Quotas");

        migrationBuilder.DropColumn(
            name: "CustomPeriodStart",
            table: "Quotas");

        migrationBuilder.DropColumn(
            name: "OrgNodeIdsJson",
            table: "NetworkAccessPolicies");

        migrationBuilder.DropColumn(
            name: "RoleIdsJson",
            table: "NetworkAccessPolicies");

        migrationBuilder.DropColumn(
            name: "RowVersion",
            table: "AuthorizationRequests");
    }
}
