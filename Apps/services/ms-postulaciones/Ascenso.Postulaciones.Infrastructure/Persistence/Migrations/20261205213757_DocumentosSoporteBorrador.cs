using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class DocumentosSoporteBorrador : Migration
{
    private static readonly string[] _columnasIndiceDocumentoRequerido =
        ["borrador_postulacion_id", "documento_requerido_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "documentos_soporte_borrador",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                borrador_postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                documento_requerido_id = table.Column<Guid>(type: "uuid", nullable: false),
                nombre_archivo_original = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                tipo_mime = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                tamanio_bytes = table.Column<long>(type: "bigint", nullable: false),
                ruta_almacenamiento = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                fecha_carga = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_documentos_soporte_borrador", x => x.id);
                table.CheckConstraint("ck_documentos_soporte_borrador_tamanio_valido", "tamanio_bytes > 0 AND tamanio_bytes <= 5242880");
                table.ForeignKey(
                    name: "fk_documentos_soporte_borrador_borradores_postulacion",
                    column: x => x.borrador_postulacion_id,
                    principalSchema: "postulaciones",
                    principalTable: "borradores_postulacion",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_documentos_soporte_borrador_documento_requerido",
            schema: "postulaciones",
            table: "documentos_soporte_borrador",
            columns: _columnasIndiceDocumentoRequerido,
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "documentos_soporte_borrador",
            schema: "postulaciones");
    }
}
