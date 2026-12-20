using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class PostulacionesYCongelamientoDocumentos : Migration
{
    private static readonly string[] _columnasDocumentoPostulacionUnico =
        ["postulacion_id", "documento_requerido_id"];

    private static readonly string[] _columnasPostulacionPostulanteConvocatoria =
        ["postulante_id", "convocatoria_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "postulaciones",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo_postulacion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                borrador_postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                convocatoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                estado = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                fecha_envio = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_postulaciones", x => x.id);
                table.CheckConstraint("ck_postulaciones_estado_valido", "estado IN ('RECIBIDA', 'RETIRADA')");
                table.ForeignKey(
                    name: "fk_postulaciones_borradores_postulacion",
                    column: x => x.borrador_postulacion_id,
                    principalSchema: "postulaciones",
                    principalTable: "borradores_postulacion",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_postulaciones_postulantes",
                    column: x => x.postulante_id,
                    principalSchema: "postulaciones",
                    principalTable: "postulantes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "documentos_postulacion",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                documento_requerido_id = table.Column<Guid>(type: "uuid", nullable: false),
                nombre_archivo_original = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                tipo_mime = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                tamanio_bytes = table.Column<long>(type: "bigint", nullable: false),
                ruta_almacenamiento = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                fecha_carga = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                congelado = table.Column<bool>(type: "boolean", nullable: false),
                estado = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_documentos_postulacion", x => x.id);
                table.CheckConstraint("ck_documentos_postulacion_estado_valido", "estado IN ('CONGELADO', 'VERIFICADO', 'RECHAZADO')");
                table.CheckConstraint("ck_documentos_postulacion_tamanio_valido", "tamanio_bytes > 0 AND tamanio_bytes <= 5242880");
                table.ForeignKey(
                    name: "fk_documentos_postulacion_postulaciones",
                    column: x => x.postulacion_id,
                    principalSchema: "postulaciones",
                    principalTable: "postulaciones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_documentos_postulacion_documento_requerido",
            schema: "postulaciones",
            table: "documentos_postulacion",
            columns: _columnasDocumentoPostulacionUnico,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_postulaciones_borrador_postulacion_id",
            schema: "postulaciones",
            table: "postulaciones",
            column: "borrador_postulacion_id");

        migrationBuilder.CreateIndex(
            name: "ux_postulaciones_codigo",
            schema: "postulaciones",
            table: "postulaciones",
            column: "codigo_postulacion",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_postulaciones_postulante_convocatoria",
            schema: "postulaciones",
            table: "postulaciones",
            columns: _columnasPostulacionPostulanteConvocatoria,
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "documentos_postulacion",
            schema: "postulaciones");

        migrationBuilder.DropTable(
            name: "postulaciones",
            schema: "postulaciones");
    }
}
