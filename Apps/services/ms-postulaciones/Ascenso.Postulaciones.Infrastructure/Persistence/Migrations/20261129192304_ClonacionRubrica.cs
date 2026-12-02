using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class ClonacionRubrica : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "rubrica_origen_clonada_id",
            schema: "postulaciones",
            table: "rubricas",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_rubricas_rubrica_origen_clonada_id",
            schema: "postulaciones",
            table: "rubricas",
            column: "rubrica_origen_clonada_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_rubricas_origen_clonada_distinta",
            schema: "postulaciones",
            table: "rubricas",
            sql: "rubrica_origen_clonada_id IS NULL OR rubrica_origen_clonada_id <> id");

        migrationBuilder.AddForeignKey(
            name: "fk_rubricas_rubrica_origen_clonada",
            schema: "postulaciones",
            table: "rubricas",
            column: "rubrica_origen_clonada_id",
            principalSchema: "postulaciones",
            principalTable: "rubricas",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_rubricas_rubrica_origen_clonada",
            schema: "postulaciones",
            table: "rubricas");

        migrationBuilder.DropIndex(
            name: "ix_rubricas_rubrica_origen_clonada_id",
            schema: "postulaciones",
            table: "rubricas");

        migrationBuilder.DropCheckConstraint(
            name: "ck_rubricas_origen_clonada_distinta",
            schema: "postulaciones",
            table: "rubricas");

        migrationBuilder.DropColumn(
            name: "rubrica_origen_clonada_id",
            schema: "postulaciones",
            table: "rubricas");
    }
}
