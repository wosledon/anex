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
public partial class _20261231010846_BindPersonalRouteModel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ModelDefinitionId",
            table: "PersonalRoutes",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_PersonalRoutes_ModelDefinitionId",
            table: "PersonalRoutes",
            column: "ModelDefinitionId");

        migrationBuilder.AddForeignKey(
            name: "FK_PersonalRoutes_Models_ModelDefinitionId",
            table: "PersonalRoutes",
            column: "ModelDefinitionId",
            principalTable: "Models",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_PersonalRoutes_Models_ModelDefinitionId",
            table: "PersonalRoutes");

        migrationBuilder.DropIndex(
            name: "IX_PersonalRoutes_ModelDefinitionId",
            table: "PersonalRoutes");

        migrationBuilder.DropColumn(
            name: "ModelDefinitionId",
            table: "PersonalRoutes");
    }
}
