using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarMensajeriaConsultas : Migration
{
    private static readonly string[] _columnasIndiceProgramaEstado = ["programa_id", "estado"];
    private static readonly string[] _columnasIndiceTipoReferencia = ["tipo_referencia", "referencia_id"];
    private static readonly string[] _columnasIndiceSolicitanteFecha = ["usuario_solicitante_id", "fecha_ultimo_mensaje"];
    private static readonly string[] _columnasIndiceMensajesConsulta = ["consulta_id", "fecha_envio", "id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "consultas",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_solicitante_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_referencia = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                postulacion_id = table.Column<Guid>(type: "uuid", nullable: true),
                beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                asunto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                coordinador_asignado_id = table.Column<Guid>(type: "uuid", nullable: true),
                fecha_ultimo_mensaje = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_consultas", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "mensajes_consulta",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                consulta_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_remitente_id = table.Column<Guid>(type: "uuid", nullable: false),
                rol_remitente = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                contenido = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                leido = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                fecha_envio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                fecha_lectura = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_mensajes_consulta", x => x.id);
                table.ForeignKey(
                    name: "FK_mensajes_consulta_consultas_consulta_id",
                    column: x => x.consulta_id,
                    principalSchema: "plataforma",
                    principalTable: "consultas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_consultas_programa_estado",
            schema: "plataforma",
            table: "consultas",
            columns: _columnasIndiceProgramaEstado);

        migrationBuilder.CreateIndex(
            name: "ix_consultas_tipo_referencia_referencia",
            schema: "plataforma",
            table: "consultas",
            columns: _columnasIndiceTipoReferencia);

        migrationBuilder.CreateIndex(
            name: "ix_consultas_usuario_solicitante_fecha",
            schema: "plataforma",
            table: "consultas",
            columns: _columnasIndiceSolicitanteFecha);

        migrationBuilder.CreateIndex(
            name: "ix_mensajes_consulta_consulta_fecha_id",
            schema: "plataforma",
            table: "mensajes_consulta",
            columns: _columnasIndiceMensajesConsulta);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "mensajes_consulta",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "consultas",
            schema: "plataforma");
    }
}
