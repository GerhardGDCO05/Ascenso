using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class RevisionSubsanacionYReaperturaDocumental : Migration
{
    private static readonly string[] _columnasHistorialVersionUnica =
        ["documento_postulacion_id", "numero_version"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_postulaciones_estado_valido",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropCheckConstraint(
            name: "ck_documentos_postulacion_estado_valido",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.AddColumn<string>(
            name: "causa_no_elegibilidad",
            schema: "postulaciones",
            table: "postulaciones",
            type: "varchar",
            maxLength: 40,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "estado_elegibilidad_automatica",
            schema: "postulaciones",
            table: "postulaciones",
            type: "varchar",
            maxLength: 30,
            nullable: false,
            defaultValue: "PENDIENTE");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "fecha_ultima_reapertura",
            schema: "postulaciones",
            table: "postulaciones",
            type: "timestamptz",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "justificacion_ultima_reapertura",
            schema: "postulaciones",
            table: "postulaciones",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "fecha_limite_correccion",
            schema: "postulaciones",
            table: "documentos_postulacion",
            type: "timestamptz",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "fecha_revision",
            schema: "postulaciones",
            table: "documentos_postulacion",
            type: "timestamptz",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "motivo_rechazo",
            schema: "postulaciones",
            table: "documentos_postulacion",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "usuario_revisor_id",
            schema: "postulaciones",
            table: "documentos_postulacion",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "version_actual",
            schema: "postulaciones",
            table: "documentos_postulacion",
            type: "integer",
            nullable: false,
            defaultValue: 1);

        migrationBuilder.Sql(
            """
            UPDATE postulaciones.documentos_postulacion
            SET estado = 'CARGADO'
            WHERE estado = 'CONGELADO';

            UPDATE postulaciones.documentos_postulacion
            SET estado = 'APROBADO'
            WHERE estado = 'VERIFICADO';
            """);

        migrationBuilder.CreateTable(
            name: "historial_documentos_postulacion",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                documento_postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                numero_version = table.Column<int>(type: "integer", nullable: false),
                nombre_archivo_original = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                tipo_mime = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                tamanio_bytes = table.Column<long>(type: "bigint", nullable: false),
                ruta_almacenamiento = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                hash_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                estado = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                observacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                fecha_registro = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_historial_documentos_postulacion", x => x.id);
                table.CheckConstraint("ck_historial_documentos_postulacion_estado_valido", "estado IN ('CARGADO', 'EN_REVISION', 'APROBADO', 'RECHAZADO', 'CORREGIDO', 'NO_SUBSANADO')");
                table.CheckConstraint("ck_historial_documentos_postulacion_tamanio_valido", "tamanio_bytes > 0 AND tamanio_bytes <= 5242880");
                table.CheckConstraint("ck_historial_documentos_postulacion_version_valida", "numero_version > 0");
                table.ForeignKey(
                    name: "fk_historial_documentos_postulacion_documentos",
                    column: x => x.documento_postulacion_id,
                    principalSchema: "postulaciones",
                    principalTable: "documentos_postulacion",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_postulaciones_causa_no_elegibilidad_valida",
            schema: "postulaciones",
            table: "postulaciones",
            sql: "causa_no_elegibilidad IS NULL OR causa_no_elegibilidad IN ('REGLA_ELEGIBILIDAD', 'DOCUMENTACION_NO_SUBSANADA')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_postulaciones_elegibilidad_automatica_valida",
            schema: "postulaciones",
            table: "postulaciones",
            sql: "estado_elegibilidad_automatica IN ('PENDIENTE', 'APROBADA', 'ANULADA_POR_EXCEPCION', 'RECHAZADA')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_postulaciones_estado_valido",
            schema: "postulaciones",
            table: "postulaciones",
            sql: "estado IN ('RECIBIDA', 'EN_VERIFICACION', 'EN_EVALUACION', 'NO_ELEGIBLE', 'OTORGADA', 'RECHAZADA', 'RETIRADA')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_documentos_postulacion_estado_valido",
            schema: "postulaciones",
            table: "documentos_postulacion",
            sql: "estado IN ('CARGADO', 'EN_REVISION', 'APROBADO', 'RECHAZADO', 'CORREGIDO', 'NO_SUBSANADO')");

        migrationBuilder.CreateIndex(
            name: "ux_historial_documentos_postulacion_version",
            schema: "postulaciones",
            table: "historial_documentos_postulacion",
            columns: _columnasHistorialVersionUnica,
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "historial_documentos_postulacion",
            schema: "postulaciones");

        migrationBuilder.DropCheckConstraint(
            name: "ck_postulaciones_causa_no_elegibilidad_valida",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropCheckConstraint(
            name: "ck_postulaciones_elegibilidad_automatica_valida",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropCheckConstraint(
            name: "ck_postulaciones_estado_valido",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropCheckConstraint(
            name: "ck_documentos_postulacion_estado_valido",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.DropColumn(
            name: "causa_no_elegibilidad",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropColumn(
            name: "estado_elegibilidad_automatica",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropColumn(
            name: "fecha_ultima_reapertura",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropColumn(
            name: "justificacion_ultima_reapertura",
            schema: "postulaciones",
            table: "postulaciones");

        migrationBuilder.DropColumn(
            name: "fecha_limite_correccion",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.DropColumn(
            name: "fecha_revision",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.DropColumn(
            name: "motivo_rechazo",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.DropColumn(
            name: "usuario_revisor_id",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.DropColumn(
            name: "version_actual",
            schema: "postulaciones",
            table: "documentos_postulacion");

        migrationBuilder.AddCheckConstraint(
            name: "ck_postulaciones_estado_valido",
            schema: "postulaciones",
            table: "postulaciones",
            sql: "estado IN ('RECIBIDA', 'RETIRADA')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_documentos_postulacion_estado_valido",
            schema: "postulaciones",
            table: "documentos_postulacion",
            sql: "estado IN ('CONGELADO', 'VERIFICADO', 'RECHAZADO')");
    }
}
