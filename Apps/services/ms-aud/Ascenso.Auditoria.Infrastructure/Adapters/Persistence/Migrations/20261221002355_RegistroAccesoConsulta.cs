using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RegistroAccesoConsulta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "registro_acceso_consulta",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recurso = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    roles_consultor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    postulante_consultado_id = table.Column<Guid>(type: "uuid", nullable: true),
                    filtros = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    fecha_consulta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consultor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registro_acceso_consulta", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_registro_acceso_consulta_consultor",
                schema: "audit",
                table: "registro_acceso_consulta",
                column: "consultor_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_acceso_consulta_fecha",
                schema: "audit",
                table: "registro_acceso_consulta",
                column: "fecha_consulta");

            migrationBuilder.CreateIndex(
                name: "ix_registro_acceso_consulta_postulante",
                schema: "audit",
                table: "registro_acceso_consulta",
                column: "postulante_consultado_id");

            // HU-28B: la constancia de cada consulta administrativa es append-only.
            migrationBuilder.Sql(
                """
                CREATE TRIGGER tr_registro_acceso_consulta_inmutable
                    BEFORE UPDATE OR DELETE ON audit.registro_acceso_consulta
                    FOR EACH ROW EXECUTE FUNCTION audit.bloquear_modificacion_historial();

                CREATE TRIGGER tr_registro_acceso_consulta_sin_truncate
                    BEFORE TRUNCATE ON audit.registro_acceso_consulta
                    FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS tr_registro_acceso_consulta_sin_truncate ON audit.registro_acceso_consulta;
                DROP TRIGGER IF EXISTS tr_registro_acceso_consulta_inmutable ON audit.registro_acceso_consulta;
                """);

            migrationBuilder.DropTable(
                name: "registro_acceso_consulta",
                schema: "audit");
        }
    }
}
