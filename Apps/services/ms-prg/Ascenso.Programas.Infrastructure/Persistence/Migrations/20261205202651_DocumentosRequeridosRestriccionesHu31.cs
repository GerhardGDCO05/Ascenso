using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class DocumentosRequeridosRestriccionesHu31 : Migration
{
    private static readonly string[] _columnasIndiceConvocatoriaNombre = ["convocatoria_id", "nombre"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_documento_requerido_tamanio_positivo",
            schema: "programas",
            table: "documentos_requeridos");

        migrationBuilder.CreateIndex(
            name: "ux_documentos_requeridos_convocatoria_nombre",
            schema: "programas",
            table: "documentos_requeridos",
            columns: _columnasIndiceConvocatoriaNombre,
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_documento_requerido_tamanio_positivo",
            schema: "programas",
            table: "documentos_requeridos",
            sql: "tamanio_maximo_mb BETWEEN 1 AND 5");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_documentos_requeridos_convocatoria_nombre",
            schema: "programas",
            table: "documentos_requeridos");

        migrationBuilder.DropCheckConstraint(
            name: "ck_documento_requerido_tamanio_positivo",
            schema: "programas",
            table: "documentos_requeridos");

        migrationBuilder.AddCheckConstraint(
            name: "ck_documento_requerido_tamanio_positivo",
            schema: "programas",
            table: "documentos_requeridos",
            sql: "tamanio_maximo_mb > 0");
    }
}
