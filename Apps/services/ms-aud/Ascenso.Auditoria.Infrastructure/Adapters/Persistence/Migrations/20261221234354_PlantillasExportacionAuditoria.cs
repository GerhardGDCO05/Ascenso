using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlantillasExportacionAuditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "plantilla_exportacion_auditoria",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_plantilla = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    periodos_academicos_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    programas_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    donantes_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    universidades_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    incluir_resumen_fondos_desembolsados = table.Column<bool>(type: "boolean", nullable: false),
                    incluir_nominas_becarios = table.Column<bool>(type: "boolean", nullable: false),
                    incluir_respaldos_contables = table.Column<bool>(type: "boolean", nullable: false),
                    formato_preferido = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    creado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_plantilla_exportacion_auditoria", x => x.id);
                    table.CheckConstraint("ck_plantilla_exportacion_con_periodo", "cardinality(periodos_academicos_ids) > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ux_plantilla_exportacion_nombre_activa",
                schema: "audit",
                table: "plantilla_exportacion_auditoria",
                column: "nombre_plantilla",
                unique: true,
                filter: "activa = true");

            // Las plantillas se desactivan, nunca se borran: los paquetes generados las referencian (HU-36A).
            migrationBuilder.Sql("""
                CREATE TRIGGER tr_plantilla_exportacion_sin_borrado
                    BEFORE DELETE ON audit.plantilla_exportacion_auditoria
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                CREATE TRIGGER tr_plantilla_exportacion_sin_truncate
                    BEFORE TRUNCATE ON audit.plantilla_exportacion_auditoria
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS tr_plantilla_exportacion_sin_truncate ON audit.plantilla_exportacion_auditoria;
                DROP TRIGGER IF EXISTS tr_plantilla_exportacion_sin_borrado ON audit.plantilla_exportacion_auditoria;
                """);

            migrationBuilder.DropTable(
                name: "plantilla_exportacion_auditoria",
                schema: "audit");
        }
    }
}
