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
// Modified to add admin-managed identity providers (2026-12-25).
using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anex.Infrastructure.Persistence.Migrations.Postgres;

/// <inheritdoc />
public partial class _20261225072710_AddIdentityProviderManagementPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "IdentityProviders",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ProviderId = table.Column<string>(type: "text", nullable: false),
                DisplayName = table.Column<string>(type: "text", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                ClientId = table.Column<string>(type: "text", nullable: false),
                ProtectedClientSecret = table.Column<string>(type: "text", nullable: true),
                Authority = table.Column<string>(type: "text", nullable: true),
                Scopes = table.Column<string>(type: "text", nullable: true),
                TenantRestriction = table.Column<string>(type: "text", nullable: true),
                SubjectClaim = table.Column<string>(type: "text", nullable: true),
                EmailClaim = table.Column<string>(type: "text", nullable: true),
                DisplayNameClaim = table.Column<string>(type: "text", nullable: true),
                Enabled = table.Column<bool>(type: "boolean", nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdentityProviders", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IdentityProviders_Enabled_SortOrder",
            table: "IdentityProviders",
            columns: new[] { "Enabled", "SortOrder" });

        migrationBuilder.CreateIndex(
            name: "IX_IdentityProviders_ProviderId",
            table: "IdentityProviders",
            column: "ProviderId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "IdentityProviders");
    }
}
