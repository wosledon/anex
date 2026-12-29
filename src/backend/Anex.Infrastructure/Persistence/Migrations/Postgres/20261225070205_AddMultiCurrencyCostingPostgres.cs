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
// Modified to preserve the original currency when backfilling historical call costs (2026-12-29).
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Anex.Infrastructure.Persistence.Migrations.Postgres;

/// <inheritdoc />
public partial class _20261225070205_AddMultiCurrencyCostingPostgres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Currency",
            table: "Quotas",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "CachedInputPerMillion",
            table: "PersonalModelOffers",
            type: "numeric",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "BaseCurrency",
            table: "CallDetails",
            type: "text",
            nullable: false,
            defaultValue: "CNY");

        migrationBuilder.AddColumn<decimal>(
            name: "ExchangeRate",
            table: "CallDetails",
            type: "numeric",
            nullable: false,
            defaultValue: 1m);

        migrationBuilder.AddColumn<decimal>(
            name: "NormalizedCachedSavings",
            table: "CallDetails",
            type: "numeric",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<decimal>(
            name: "NormalizedCost",
            table: "CallDetails",
            type: "numeric",
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.Sql("UPDATE \"CallDetails\" SET \"NormalizedCost\" = COALESCE(\"SupplierReportedCost\", \"EstimatedCost\"), \"BaseCurrency\" = \"Currency\";");
        migrationBuilder.Sql("UPDATE \"Quotas\" SET \"Currency\" = 'CNY' WHERE \"Dimension\" = 'Amount' AND \"Currency\" IS NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "Currency",
            table: "Quotas");

        migrationBuilder.DropColumn(
            name: "CachedInputPerMillion",
            table: "PersonalModelOffers");

        migrationBuilder.DropColumn(
            name: "BaseCurrency",
            table: "CallDetails");

        migrationBuilder.DropColumn(
            name: "ExchangeRate",
            table: "CallDetails");

        migrationBuilder.DropColumn(
            name: "NormalizedCachedSavings",
            table: "CallDetails");

        migrationBuilder.DropColumn(
            name: "NormalizedCost",
            table: "CallDetails");
    }
}
