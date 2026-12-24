using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PaquetesAuditoriaExterna : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "exportacion_auditoria_externa",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plantilla_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodos_academicos_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    formato_resumen = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    fecha_corte_datos = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    verificado_2fa_en_solicitud = table.Column<bool>(type: "boolean", nullable: false),
                    sumatoria_desembolsos_verificada = table.Column<bool>(type: "boolean", nullable: false),
                    neto_desembolsado_por_moneda = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    numero_movimientos = table.Column<int>(type: "integer", nullable: false),
                    numero_becarios = table.Column<int>(type: "integer", nullable: false),
                    hash_sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    tamanio_bytes = table.Column<long>(type: "bigint", nullable: false),
                    fecha_generacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    generado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exportacion_auditoria_externa", x => x.id);
                    table.CheckConstraint("ck_exportacion_auditoria_2fa", "verificado_2fa_en_solicitud = true");
                    table.CheckConstraint("ck_exportacion_auditoria_sumatoria", "sumatoria_desembolsos_verificada = true");
                    table.ForeignKey(
                        name: "fk_exportacion_auditoria_plantilla",
                        column: x => x.plantilla_id,
                        principalSchema: "audit",
                        principalTable: "plantilla_exportacion_auditoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exportacion_auditoria_plantilla_fecha",
                schema: "audit",
                table: "exportacion_auditoria_externa",
                columns: new[] { "plantilla_id", "fecha_generacion" });

            // Constancia append-only del paquete entregado al auditor externo (HU-36B).
            migrationBuilder.Sql("""
                CREATE TRIGGER tr_exportacion_auditoria_externa_inmutable
                    BEFORE UPDATE OR DELETE ON audit.exportacion_auditoria_externa
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                CREATE TRIGGER tr_exportacion_auditoria_externa_sin_truncate
                    BEFORE TRUNCATE ON audit.exportacion_auditoria_externa
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS tr_exportacion_auditoria_externa_sin_truncate ON audit.exportacion_auditoria_externa;
                DROP TRIGGER IF EXISTS tr_exportacion_auditoria_externa_inmutable ON audit.exportacion_auditoria_externa;
                """);

            migrationBuilder.DropTable(
                name: "exportacion_auditoria_externa",
                schema: "audit");
        }
    }
}
