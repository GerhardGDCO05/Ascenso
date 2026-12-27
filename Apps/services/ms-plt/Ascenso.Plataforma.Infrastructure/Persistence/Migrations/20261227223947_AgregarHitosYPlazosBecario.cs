using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarHitosYPlazosBecario : Migration
{
    private static readonly string[] _columnasExpediente = ["tipo_expediente", "expediente_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.CreateTable(
            name: "expedientes_destinatario",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_expediente = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                expediente_id = table.Column<Guid>(type: "uuid", nullable: false),
                postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                programa_beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: true),
                codigo_expediente = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_expedientes_destinatario", x => x.id);
                table.CheckConstraint("ck_expedientes_destinatario_tipo", "tipo_expediente IN ('POSTULACION', 'BECA')");
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "tipo_plazo IN ('EVALUACION_COMITE', 'ENTREGA_REPORTE_ACADEMICO', 'SUBSANACION_DOCUMENTAL', 'ACEPTACION_OFERTA', 'SOLICITUD_RENOVACION')");

        migrationBuilder.CreateIndex(
            name: "ux_expedientes_destinatario_expediente",
            schema: "plataforma",
            table: "expedientes_destinatario",
            columns: _columnasExpediente,
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "expedientes_destinatario",
            schema: "plataforma");

        migrationBuilder.DropCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados");

        migrationBuilder.AddCheckConstraint(
            name: "ck_plazos_vigilados_tipo_plazo",
            schema: "plataforma",
            table: "plazos_vigilados",
            sql: "tipo_plazo IN ('EVALUACION_COMITE', 'ENTREGA_REPORTE_ACADEMICO')");
    }
}
