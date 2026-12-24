using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCamposRenovacionCalendarioYPlan : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "costo_matricula_referencia_id",
                schema: "programas",
                table: "planes_desembolso_programa",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "requiere_nueva_firma",
                schema: "programas",
                table: "planes_desembolso_programa",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "url_plantilla_compromiso",
                schema: "programas",
                table: "planes_desembolso_programa",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "periodo_siguiente_id",
                schema: "programas",
                table: "calendarios_academicos_programa",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_planes_desembolso_programa_costo_matricula_referencia_id",
                schema: "programas",
                table: "planes_desembolso_programa",
                column: "costo_matricula_referencia_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_calendarios_academicos_periodo_siguiente_distinto",
                schema: "programas",
                table: "calendarios_academicos_programa",
                sql: "periodo_siguiente_id IS NULL OR periodo_siguiente_id <> periodo_academico_id");

            migrationBuilder.AddForeignKey(
                name: "fk_planes_desembolso_programa_costo_matricula",
                schema: "programas",
                table: "planes_desembolso_programa",
                column: "costo_matricula_referencia_id",
                principalSchema: "programas",
                principalTable: "costos_matricula_referencia",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_planes_desembolso_programa_costo_matricula",
                schema: "programas",
                table: "planes_desembolso_programa");

            migrationBuilder.DropIndex(
                name: "IX_planes_desembolso_programa_costo_matricula_referencia_id",
                schema: "programas",
                table: "planes_desembolso_programa");

            migrationBuilder.DropCheckConstraint(
                name: "ck_calendarios_academicos_periodo_siguiente_distinto",
                schema: "programas",
                table: "calendarios_academicos_programa");

            migrationBuilder.DropColumn(
                name: "costo_matricula_referencia_id",
                schema: "programas",
                table: "planes_desembolso_programa");

            migrationBuilder.DropColumn(
                name: "requiere_nueva_firma",
                schema: "programas",
                table: "planes_desembolso_programa");

            migrationBuilder.DropColumn(
                name: "url_plantilla_compromiso",
                schema: "programas",
                table: "planes_desembolso_programa");

            migrationBuilder.DropColumn(
                name: "periodo_siguiente_id",
                schema: "programas",
                table: "calendarios_academicos_programa");
        }
    }
}
