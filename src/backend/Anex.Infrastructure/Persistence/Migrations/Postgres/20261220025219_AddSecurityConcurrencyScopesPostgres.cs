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
public partial class _20261220025219_AddSecurityConcurrencyScopesPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CustomPeriodEnd",
            table: "Quotas",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CustomPeriodStart",
            table: "Quotas",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "OrgNodeIdsJson",
            table: "NetworkAccessPolicies",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "RoleIdsJson",
            table: "NetworkAccessPolicies",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "RowVersion",
            table: "AuthorizationRequests",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.Sql("""
            CREATE FUNCTION "anex_set_refresh_token_row_version"() RETURNS trigger AS $function$
            BEGIN
                NEW."RowVersion" := OLD."RowVersion" + 1;
                RETURN NEW;
            END;
            $function$ LANGUAGE plpgsql;
            CREATE TRIGGER "TR_RefreshTokens_RowVersion" BEFORE UPDATE ON "RefreshTokens"
            FOR EACH ROW EXECUTE FUNCTION "anex_set_refresh_token_row_version"();
            CREATE FUNCTION "anex_set_authorization_request_row_version"() RETURNS trigger AS $function$
            BEGIN
                NEW."RowVersion" := OLD."RowVersion" + 1;
                RETURN NEW;
            END;
            $function$ LANGUAGE plpgsql;
            CREATE TRIGGER "TR_AuthorizationRequests_RowVersion" BEFORE UPDATE ON "AuthorizationRequests"
            FOR EACH ROW EXECUTE FUNCTION "anex_set_authorization_request_row_version"();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER "TR_AuthorizationRequests_RowVersion" ON "AuthorizationRequests";
            DROP FUNCTION "anex_set_authorization_request_row_version"();
            DROP TRIGGER "TR_RefreshTokens_RowVersion" ON "RefreshTokens";
            DROP FUNCTION "anex_set_refresh_token_row_version"();
            """);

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
