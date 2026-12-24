using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HistorialBecario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "evento_historial_becario",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    historial_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_hecho = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    postulante_estudiante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cadena_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_entidad = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    entidad_referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado_anterior = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    estado_nuevo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    motivo_justificado = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    tiene_justificacion_detallada = table.Column<bool>(type: "boolean", nullable: false),
                    autorizacion_otp_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado_terminal_irreversible = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_recepcion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_historial_becario", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_evento_historial_becario_beca",
                schema: "audit",
                table: "evento_historial_becario",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_evento_historial_becario_cadena",
                schema: "audit",
                table: "evento_historial_becario",
                column: "cadena_beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_evento_historial_becario_postulante_fecha",
                schema: "audit",
                table: "evento_historial_becario",
                columns: new[] { "postulante_estudiante_id", "fecha_hecho" });

            migrationBuilder.CreateIndex(
                name: "ix_evento_historial_becario_programa_periodo",
                schema: "audit",
                table: "evento_historial_becario",
                columns: new[] { "programa_beca_id", "periodo_academico_id" });

            migrationBuilder.CreateIndex(
                name: "ux_evento_historial_becario_evento_origen",
                schema: "audit",
                table: "evento_historial_becario",
                column: "evento_origen_id",
                unique: true);

            // RF-28: el historial del becario es append-only, igual que la bitácora.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION audit.bloquear_modificacion_historial()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION '% es inmutable: % no permitido', TG_TABLE_NAME, TG_OP
                        USING ERRCODE = 'P0001';
                END;
                $$;

                CREATE TRIGGER tr_evento_historial_becario_inmutable
                    BEFORE UPDATE OR DELETE ON audit.evento_historial_becario
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_historial();

                CREATE TRIGGER tr_evento_historial_becario_sin_truncate
                    BEFORE TRUNCATE ON audit.evento_historial_becario
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS tr_evento_historial_becario_sin_truncate ON audit.evento_historial_becario;
                DROP TRIGGER IF EXISTS tr_evento_historial_becario_inmutable ON audit.evento_historial_becario;
                DROP FUNCTION IF EXISTS audit.bloquear_modificacion_historial();
                """);

            migrationBuilder.DropTable(
                name: "evento_historial_becario",
                schema: "audit");
        }
    }
}
