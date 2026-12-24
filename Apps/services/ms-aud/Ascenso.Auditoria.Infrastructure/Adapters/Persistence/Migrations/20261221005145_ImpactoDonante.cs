using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImpactoDonante : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "donante_id",
                schema: "audit",
                table: "hecho_reporte_institucional",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "promedio_academico",
                schema: "audit",
                table: "hecho_reporte_institucional",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rango_ingreso_familiar",
                schema: "audit",
                table: "hecho_reporte_institucional",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "consentimiento_datos_becario",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_estudiante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    donante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permite_datos_individuales = table.Column<bool>(type: "boolean", nullable: false),
                    alcance_consentimiento = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    fecha_consentimiento = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    revocado = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_revocacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consentimiento_datos_becario", x => x.id);
                    table.CheckConstraint("ck_consentimiento_revocacion_coherente", "(revocado = false AND fecha_revocacion IS NULL) OR (revocado = true AND fecha_revocacion IS NOT NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "ix_hecho_reporte_donante",
                schema: "audit",
                table: "hecho_reporte_institucional",
                column: "donante_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_hecho_reporte_promedio_rango",
                schema: "audit",
                table: "hecho_reporte_institucional",
                sql: "promedio_academico IS NULL OR promedio_academico BETWEEN 0 AND 20");

            migrationBuilder.CreateIndex(
                name: "ix_consentimiento_donante",
                schema: "audit",
                table: "consentimiento_datos_becario",
                column: "donante_id");

            migrationBuilder.CreateIndex(
                name: "ix_consentimiento_postulante",
                schema: "audit",
                table: "consentimiento_datos_becario",
                column: "postulante_estudiante_id");

            migrationBuilder.CreateIndex(
                name: "ux_consentimiento_vigente_beca_donante",
                schema: "audit",
                table: "consentimiento_datos_becario",
                columns: new[] { "beca_id", "donante_id" },
                unique: true,
                filter: "revocado = false");

            // RN-AUD-02: el consentimiento no se borra; solo puede pasar de vigente a
            // revocado, y sus datos de origen no cambian.
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION audit.proteger_consentimiento_datos_becario()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        RAISE EXCEPTION 'El consentimiento es inmutable: no puede eliminarse.';
                    END IF;
                    IF OLD.revocado THEN
                        RAISE EXCEPTION 'El consentimiento es inmutable: ya fue revocado.';
                    END IF;
                    IF NEW.postulante_estudiante_id <> OLD.postulante_estudiante_id
                        OR NEW.beca_id <> OLD.beca_id
                        OR NEW.donante_id <> OLD.donante_id
                        OR NEW.alcance_consentimiento <> OLD.alcance_consentimiento
                        OR NEW.fecha_consentimiento <> OLD.fecha_consentimiento
                        OR NEW.permite_datos_individuales <> OLD.permite_datos_individuales THEN
                        RAISE EXCEPTION 'El consentimiento es inmutable: solo puede revocarse.';
                    END IF;
                    RETURN NEW;
                END;
                $$;

                CREATE TRIGGER tr_consentimiento_datos_becario_proteger
                BEFORE UPDATE OR DELETE ON audit.consentimiento_datos_becario
                FOR EACH ROW EXECUTE FUNCTION audit.proteger_consentimiento_datos_becario();

                CREATE TRIGGER tr_consentimiento_datos_becario_truncate
                BEFORE TRUNCATE ON audit.consentimiento_datos_becario
                FOR EACH STATEMENT EXECUTE FUNCTION audit.bloquear_modificacion_historial();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS audit.proteger_consentimiento_datos_becario() CASCADE;");

            migrationBuilder.DropTable(
                name: "consentimiento_datos_becario",
                schema: "audit");

            migrationBuilder.DropIndex(
                name: "ix_hecho_reporte_donante",
                schema: "audit",
                table: "hecho_reporte_institucional");

            migrationBuilder.DropCheckConstraint(
                name: "ck_hecho_reporte_promedio_rango",
                schema: "audit",
                table: "hecho_reporte_institucional");

            migrationBuilder.DropColumn(
                name: "donante_id",
                schema: "audit",
                table: "hecho_reporte_institucional");

            migrationBuilder.DropColumn(
                name: "promedio_academico",
                schema: "audit",
                table: "hecho_reporte_institucional");

            migrationBuilder.DropColumn(
                name: "rango_ingreso_familiar",
                schema: "audit",
                table: "hecho_reporte_institucional");
        }
    }
}
