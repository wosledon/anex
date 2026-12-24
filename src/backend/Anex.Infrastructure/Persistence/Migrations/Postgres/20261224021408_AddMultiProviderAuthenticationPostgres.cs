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
public partial class _20261224021408_AddMultiProviderAuthenticationPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AuthenticationMethods",
            table: "AuthorizationRequests",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "AuthenticationTime",
            table: "AuthorizationRequests",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ProviderId",
            table: "AuthorizationRequests",
            type: "text",
            nullable: false,
            defaultValue: "company");

        migrationBuilder.CreateTable(
            name: "ExternalIdentities",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                ProviderId = table.Column<string>(type: "text", nullable: false),
                Subject = table.Column<string>(type: "text", nullable: false),
                TenantId = table.Column<string>(type: "text", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ExternalIdentities", x => x.Id);
                table.ForeignKey(
                    name: "FK_ExternalIdentities_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "LocalPasswordCredentials",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                NormalizedUsername = table.Column<string>(type: "text", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: false),
                Salt = table.Column<string>(type: "text", nullable: false),
                Iterations = table.Column<int>(type: "integer", nullable: false),
                FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                LockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LocalPasswordCredentials", x => x.Id);
                table.ForeignKey(
                    name: "FK_LocalPasswordCredentials_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ExternalIdentities_ProviderId_TenantId_Subject",
            table: "ExternalIdentities",
            columns: new[] { "ProviderId", "TenantId", "Subject" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ExternalIdentities_UserId",
            table: "ExternalIdentities",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_LocalPasswordCredentials_NormalizedUsername",
            table: "LocalPasswordCredentials",
            column: "NormalizedUsername",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_LocalPasswordCredentials_UserId",
            table: "LocalPasswordCredentials",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ExternalIdentities");

        migrationBuilder.DropTable(
            name: "LocalPasswordCredentials");

        migrationBuilder.DropColumn(
            name: "AuthenticationMethods",
            table: "AuthorizationRequests");

        migrationBuilder.DropColumn(
            name: "AuthenticationTime",
            table: "AuthorizationRequests");

        migrationBuilder.DropColumn(
            name: "ProviderId",
            table: "AuthorizationRequests");
    }
}
