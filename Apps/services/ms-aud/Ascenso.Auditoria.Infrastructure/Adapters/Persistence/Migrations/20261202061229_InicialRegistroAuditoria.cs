using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InicialRegistroAuditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.CreateTable(
                name: "registro_auditoria",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    secuencia = table.Column<long>(type: "bigint", nullable: false),
                    evento_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    microservicio_origen = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    fecha_hora_exacta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    rol_autor = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    nombre_autor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    tipo_accion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    entidad_afectada = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    id_entidad_afectada = table.Column<Guid>(type: "uuid", nullable: false),
                    estado_anterior = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    estado_nuevo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    motivo_justificado = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    postulante_estudiante_id = table.Column<Guid>(type: "uuid", nullable: true),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operacion_critica_con_otp = table.Column<bool>(type: "boolean", nullable: false),
                    hash_anterior = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    hash_registro = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registro_auditoria", x => x.id);
                    table.CheckConstraint("ck_registro_auditoria_motivo_no_vacio", "length(btrim(motivo_justificado)) > 0");
                    table.CheckConstraint("ck_registro_auditoria_secuencia_positiva", "secuencia >= 1");
                });

            migrationBuilder.CreateIndex(
                name: "ix_registro_auditoria_beca",
                schema: "audit",
                table: "registro_auditoria",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_auditoria_fecha_hora",
                schema: "audit",
                table: "registro_auditoria",
                column: "fecha_hora_exacta");

            migrationBuilder.CreateIndex(
                name: "ix_registro_auditoria_postulante",
                schema: "audit",
                table: "registro_auditoria",
                column: "postulante_estudiante_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_auditoria_programa",
                schema: "audit",
                table: "registro_auditoria",
                column: "programa_beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_auditoria_usuario_autor",
                schema: "audit",
                table: "registro_auditoria",
                column: "usuario_autor_id");

            migrationBuilder.CreateIndex(
                name: "ux_registro_auditoria_evento_origen",
                schema: "audit",
                table: "registro_auditoria",
                column: "evento_origen_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_registro_auditoria_secuencia",
                schema: "audit",
                table: "registro_auditoria",
                column: "secuencia",
                unique: true);

            // RN-AUD-01: la bitácora es append-only. El motor rechaza cualquier
            // UPDATE, DELETE o TRUNCATE aunque se ejecute fuera de la aplicación.
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION audit.bloquear_modificacion_registro()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    RAISE EXCEPTION 'RegistroAuditoria es inmutable: % no permitido', TG_OP
                        USING ERRCODE = 'P0001';
                END;
                $$;

                CREATE TRIGGER tr_registro_auditoria_inmutable
                    BEFORE UPDATE OR DELETE ON audit.registro_auditoria
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_registro();

                CREATE TRIGGER tr_registro_auditoria_sin_truncate
                    BEFORE TRUNCATE ON audit.registro_auditoria
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_registro();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS tr_registro_auditoria_sin_truncate ON audit.registro_auditoria;
                DROP TRIGGER IF EXISTS tr_registro_auditoria_inmutable ON audit.registro_auditoria;
                DROP FUNCTION IF EXISTS audit.bloquear_modificacion_registro();
                """);

            migrationBuilder.DropTable(
                name: "registro_auditoria",
                schema: "audit");
        }
    }
}
