using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExportacionImpacto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exportacion_reporte_impacto",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    donante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: true),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                    formato = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    fecha_corte_datos = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hash_sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    tamanio_bytes = table.Column<long>(type: "bigint", nullable: false),
                    numero_becarios = table.Column<long>(type: "bigint", nullable: false),
                    incluye_casos_individuales = table.Column<bool>(type: "boolean", nullable: false),
                    sello_institucional_incluido = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_generacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    generado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exportacion_reporte_impacto", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exportacion_impacto_donante_fecha",
                schema: "audit",
                table: "exportacion_reporte_impacto",
                columns: new[] { "donante_id", "fecha_generacion" });

            migrationBuilder.CreateIndex(
                name: "ix_exportacion_impacto_usuario",
                schema: "audit",
                table: "exportacion_reporte_impacto",
                column: "generado_por_usuario_id");

            // La constancia de exportación es append-only, igual que el resto de la bitácora.
            migrationBuilder.Sql("""
                CREATE TRIGGER tr_exportacion_reporte_impacto_inmutable
                    BEFORE UPDATE OR DELETE ON audit.exportacion_reporte_impacto
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_historial();

                CREATE TRIGGER tr_exportacion_reporte_impacto_sin_truncate
                    BEFORE TRUNCATE ON audit.exportacion_reporte_impacto
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exportacion_reporte_impacto",
                schema: "audit");
        }
    }
}
