using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReporteInstitucional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "hecho_reporte_institucional",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    microservicio_origen = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tipo_hecho = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    fecha_hecho = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_aliada_id = table.Column<Guid>(type: "uuid", nullable: true),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: true),
                    postulante_estudiante_id = table.Column<Guid>(type: "uuid", nullable: true),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: true),
                    fecha_recepcion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hecho_reporte_institucional", x => x.id);
                    table.CheckConstraint("ck_hecho_reporte_monto_no_negativo", "monto >= 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_hecho_reporte_beca",
                schema: "audit",
                table: "hecho_reporte_institucional",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_hecho_reporte_tipo_periodo_programa",
                schema: "audit",
                table: "hecho_reporte_institucional",
                columns: new[] { "tipo_hecho", "periodo_academico_id", "programa_beca_id" });

            migrationBuilder.CreateIndex(
                name: "ix_hecho_reporte_universidad_carrera",
                schema: "audit",
                table: "hecho_reporte_institucional",
                columns: new[] { "universidad_aliada_id", "carrera_id" });

            migrationBuilder.CreateIndex(
                name: "ux_hecho_reporte_evento_origen",
                schema: "audit",
                table: "hecho_reporte_institucional",
                column: "evento_origen_id",
                unique: true);

            // RF-34: la proyección de reportería es append-only.
            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_hecho_reporte_institucional_inmutable
                    BEFORE UPDATE OR DELETE ON audit.hecho_reporte_institucional
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_historial();

                CREATE TRIGGER tr_hecho_reporte_institucional_sin_truncate
                    BEFORE TRUNCATE ON audit.hecho_reporte_institucional
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS tr_hecho_reporte_institucional_sin_truncate ON audit.hecho_reporte_institucional;
                DROP TRIGGER IF EXISTS tr_hecho_reporte_institucional_inmutable ON audit.hecho_reporte_institucional;
                """);

            migrationBuilder.DropTable(
                name: "hecho_reporte_institucional",
                schema: "audit");
        }
    }
}
