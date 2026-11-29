using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class ConflictosInteres : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "conflictos_interes",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                convocatoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_declarante_id = table.Column<Guid>(type: "uuid", nullable: false),
                rol_declarante = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                motivo_justificado = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                fecha_declaracion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                ip_origen = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                irreversible = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                estado_seguimiento = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                asignacion_reasignada_id = table.Column<Guid>(type: "uuid", nullable: true),
                asignacion_reemplazo_id = table.Column<Guid>(type: "uuid", nullable: true),
                usuario_reemplazo_delegado_id = table.Column<Guid>(type: "uuid", nullable: true),
                tipo_delegado = table.Column<string>(type: "varchar", maxLength: 20, nullable: true),
                fecha_delegacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                delegado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_conflictos_interes", x => x.id);
                table.CheckConstraint("ck_conflictos_interes_coherencia", "(rol_declarante = 'EVALUADOR' AND asignacion_reasignada_id IS NOT NULL AND estado_seguimiento IN ('REEMPLAZADO', 'REEMPLAZO_PENDIENTE') AND tipo_delegado IS NULL AND usuario_reemplazo_delegado_id IS NULL AND fecha_delegacion IS NULL AND delegado_por_usuario_id IS NULL AND ((estado_seguimiento = 'REEMPLAZADO' AND asignacion_reemplazo_id IS NOT NULL AND asignacion_reemplazo_id <> asignacion_reasignada_id) OR (estado_seguimiento = 'REEMPLAZO_PENDIENTE' AND asignacion_reemplazo_id IS NULL))) OR (rol_declarante = 'COORDINADOR' AND asignacion_reasignada_id IS NULL AND asignacion_reemplazo_id IS NULL AND ((estado_seguimiento = 'DELEGACION_PENDIENTE' AND tipo_delegado IS NULL AND usuario_reemplazo_delegado_id IS NULL AND fecha_delegacion IS NULL AND delegado_por_usuario_id IS NULL) OR (estado_seguimiento = 'DELEGADO' AND tipo_delegado IS NOT NULL AND usuario_reemplazo_delegado_id IS NOT NULL AND fecha_delegacion IS NOT NULL AND delegado_por_usuario_id IS NOT NULL))) OR rol_declarante NOT IN ('EVALUADOR', 'COORDINADOR') OR estado_seguimiento NOT IN ('REEMPLAZADO', 'REEMPLAZO_PENDIENTE', 'DELEGACION_PENDIENTE', 'DELEGADO') OR (tipo_delegado IS NOT NULL AND tipo_delegado NOT IN ('COORDINADOR', 'DIRECCION'))");
                table.CheckConstraint("ck_conflictos_interes_estado", "estado_seguimiento IN ('REEMPLAZADO', 'REEMPLAZO_PENDIENTE', 'DELEGACION_PENDIENTE', 'DELEGADO')");
                table.CheckConstraint("ck_conflictos_interes_irreversible", "irreversible = true");
                table.CheckConstraint("ck_conflictos_interes_motivo", "length(btrim(motivo_justificado)) >= 10");
                table.CheckConstraint("ck_conflictos_interes_rol", "rol_declarante IN ('EVALUADOR', 'COORDINADOR')");
                table.CheckConstraint("ck_conflictos_interes_tipo_delegado", "tipo_delegado IS NULL OR tipo_delegado IN ('COORDINADOR', 'DIRECCION')");
                table.ForeignKey(
                    name: "fk_conflictos_interes_asignacion_reasignada",
                    column: x => x.asignacion_reasignada_id,
                    principalSchema: "postulaciones",
                    principalTable: "asignaciones_evaluacion",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_conflictos_interes_asignacion_reemplazo",
                    column: x => x.asignacion_reemplazo_id,
                    principalSchema: "postulaciones",
                    principalTable: "asignaciones_evaluacion",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_conflictos_interes_asignacion_reasignada_id",
            schema: "postulaciones",
            table: "conflictos_interes",
            column: "asignacion_reasignada_id");

        migrationBuilder.CreateIndex(
            name: "IX_conflictos_interes_asignacion_reemplazo_id",
            schema: "postulaciones",
            table: "conflictos_interes",
            column: "asignacion_reemplazo_id");

        migrationBuilder.CreateIndex(
            name: "ix_conflictos_interes_convocatoria_estado",
            schema: "postulaciones",
            table: "conflictos_interes",
            columns: ["convocatoria_id", "estado_seguimiento", "fecha_declaracion"]);

        migrationBuilder.CreateIndex(
            name: "ix_conflictos_interes_postulacion",
            schema: "postulaciones",
            table: "conflictos_interes",
            column: "postulacion_id");

        migrationBuilder.CreateIndex(
            name: "ux_conflictos_interes_declarante_postulacion",
            schema: "postulaciones",
            table: "conflictos_interes",
            columns: ["usuario_declarante_id", "postulacion_id"],
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "conflictos_interes",
            schema: "postulaciones");
    }
}
