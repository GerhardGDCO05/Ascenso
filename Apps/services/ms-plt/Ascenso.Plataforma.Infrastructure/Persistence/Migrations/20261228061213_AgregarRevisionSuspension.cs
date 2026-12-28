using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarRevisionSuspension : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_datos_academicos",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.CreateIndex(
            name: "ux_plazos_vigilados_revision_suspension",
            schema: "plataforma",
            table: "plazos_vigilados",
            column: "referencia_id",
            unique: true,
            filter: "tipo_plazo = 'REVISION_SUSPENSION'");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_datos_academicos",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "(tipo_plazo NOT IN ('ENTREGA_REPORTE_ACADEMICO', 'REVISION_SUSPENSION')) OR (beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "tipo_plazo IN ('EVALUACION_COMITE', 'ENTREGA_REPORTE_ACADEMICO', 'SUBSANACION_DOCUMENTAL', 'ACEPTACION_OFERTA', 'SOLICITUD_RENOVACION', 'REVISION_SUSPENSION')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_plazos_vigilados_revision_suspension",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_datos_academicos",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_datos_academicos",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "(tipo_plazo <> 'ENTREGA_REPORTE_ACADEMICO') OR (beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "tipo_plazo IN ('EVALUACION_COMITE', 'ENTREGA_REPORTE_ACADEMICO', 'SUBSANACION_DOCUMENTAL', 'ACEPTACION_OFERTA', 'SOLICITUD_RENOVACION')");
    }
}
