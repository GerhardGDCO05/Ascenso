using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarEventosAcademicosYGeneralizarPlazos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "nombre_programa",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200);

        migrationBuilder.AlterColumn<Guid>(
            name: "convocatoria_id",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AlterColumn<string>(
            name: "codigo_expediente",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "character varying(40)",
            maxLength: 40,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(40)",
            oldMaxLength: 40);

        migrationBuilder.AddColumn<Guid>(
            name: "beca_id",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "periodo_academico_id",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "eventos_integracion_procesados",
            schema: "plataforma",
            columns: table => new
            {
                event_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_evento = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                clave_deduplicacion_correlacion = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                fecha_procesamiento_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_eventos_integracion_procesados", x => x.event_id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_plazos_vigilados_beca_periodo",
            schema: "plataforma",
            table: "plazos_vigilados",
            columns: ["tipo_plazo", "beca_id", "periodo_academico_id"],
            filter: "beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_datos_academicos",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "(tipo_plazo <> 'ENTREGA_REPORTE_ACADEMICO') OR (beca_id IS NOT NULL AND periodo_academico_id IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_datos_comite",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "(tipo_plazo <> 'EVALUACION_COMITE') OR (convocatoria_id IS NOT NULL AND codigo_expediente IS NOT NULL AND nombre_programa IS NOT NULL)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "tipo_plazo IN ('EVALUACION_COMITE', 'ENTREGA_REPORTE_ACADEMICO')");

        migrationBuilder.CreateIndex(
            name: "ix_eventos_integracion_procesados_correlacion_beca",
            schema: "plataforma",
            table: "eventos_integracion_procesados",
            columns: ["correlation_id", "beca_id"]);

        migrationBuilder.CreateIndex(
            name: "ux_eventos_integracion_procesados_correlacion",
            schema: "plataforma",
            table: "eventos_integracion_procesados",
            column: "clave_deduplicacion_correlacion",
            unique: true,
            filter: "clave_deduplicacion_correlacion IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "eventos_integracion_procesados",
            schema: "plataforma");

        migrationBuilder.DropIndex(
            name: "ix_plazos_vigilados_beca_periodo",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_datos_academicos",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_datos_comite",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropColumn(
            name: "beca_id",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.DropColumn(
            name: "periodo_academico_id",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.AlterColumn<string>(
            name: "nombre_programa",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "character varying(200)",
            maxLength: 200,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(200)",
            oldMaxLength: 200,
            oldNullable: true);

        migrationBuilder.AlterColumn<Guid>(
            name: "convocatoria_id",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "codigo_expediente",
            schema: "plataforma",
            table: "plazos_vigilados",
            type: "character varying(40)",
            maxLength: 40,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(40)",
            oldMaxLength: 40,
            oldNullable: true);
    }
}
