using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class PausaAplazamiento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pausa_aplazamiento",
                schema: "becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_solicitud = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_pausa = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                    motivo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    justificacion_dictamen = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    fecha_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_fin_estimada = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_fin_real = table.Column<DateOnly>(type: "date", nullable: true),
                    fecha_revision_obligatoria = table.Column<DateOnly>(type: "date", nullable: true),
                    duracion_periodos_solicitada = table.Column<int>(type: "integer", nullable: false),
                    url_documento_soporte_firebase = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    hash_documento_soporte_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    tamanio_documento_soporte_bytes = table.Column<long>(type: "bigint", nullable: false),
                    tipo_mime_documento_soporte = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    estado = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                    requisitos_reactivacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    reporte_academico_reactivacion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    evaluacion_permanencia_reactivacion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    solicitado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aprobado_por_coordinador_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fecha_solicitud = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    fecha_aprobacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    suspension_desembolso_id = table.Column<Guid>(type: "uuid", nullable: true),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pausa_aplazamiento", x => x.id);
                    table.CheckConstraint("ck_pausa_aprobacion", "(estado <> 'APROBADA_ACTIVA' AND estado <> 'REACTIVADA') OR (fecha_aprobacion IS NOT NULL AND aprobado_por_coordinador_id IS NOT NULL AND suspension_desembolso_id IS NOT NULL)");
                    table.CheckConstraint("ck_pausa_duracion", "duracion_periodos_solicitada > 0");
                    table.CheckConstraint("ck_pausa_estado", "estado IN ('SOLICITADA', 'EN_REVISION', 'APROBADA_ACTIVA', 'RECHAZADA', 'REACTIVADA')");
                    table.CheckConstraint("ck_pausa_fechas", "fecha_fin_estimada >= fecha_inicio AND (fecha_fin_real IS NULL OR fecha_fin_real >= fecha_inicio) AND (fecha_revision_obligatoria IS NULL OR (fecha_revision_obligatoria >= fecha_inicio AND fecha_revision_obligatoria <= fecha_fin_estimada))");
                    table.CheckConstraint("ck_pausa_soporte", "char_length(hash_documento_soporte_sha256) = 64 AND tamanio_documento_soporte_bytes > 0 AND tipo_mime_documento_soporte = 'application/pdf'");
                    table.CheckConstraint("ck_pausa_tipo", "tipo_pausa IN ('PAUSA', 'APLAZAMIENTO')");
                    table.ForeignKey(
                        name: "fk_pausa_aplazamiento_beca",
                        column: x => x.beca_id,
                        principalSchema: "becas",
                        principalTable: "beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_pausa_abierta_por_beca",
                schema: "becas",
                table: "pausa_aplazamiento",
                column: "beca_id",
                unique: true,
                filter: "estado IN ('SOLICITADA', 'EN_REVISION', 'APROBADA_ACTIVA')");

            migrationBuilder.CreateIndex(
                name: "ux_pausa_numero_solicitud",
                schema: "becas",
                table: "pausa_aplazamiento",
                column: "numero_solicitud",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pausa_aplazamiento",
                schema: "becas");
        }
    }
}
