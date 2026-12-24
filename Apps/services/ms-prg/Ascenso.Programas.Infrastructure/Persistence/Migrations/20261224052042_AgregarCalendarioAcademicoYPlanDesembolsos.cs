using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCalendarioAcademicoYPlanDesembolsos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "calendarios_academicos_programa",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_limite_reporte_academico = table.Column<DateOnly>(type: "date", nullable: false),
                    ventana_renovacion_inicio = table.Column<DateOnly>(type: "date", nullable: true),
                    ventana_renovacion_fin = table.Column<DateOnly>(type: "date", nullable: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_calendarios_academicos_programa", x => x.id);
                    table.CheckConstraint("ck_calendarios_academicos_ventana_renovacion", "(ventana_renovacion_inicio IS NULL AND ventana_renovacion_fin IS NULL) OR (ventana_renovacion_inicio IS NOT NULL AND ventana_renovacion_fin IS NOT NULL AND ventana_renovacion_fin >= ventana_renovacion_inicio)");
                    table.ForeignKey(
                        name: "fk_calendarios_academicos_programa_programa",
                        column: x => x.programa_beca_id,
                        principalSchema: "programas",
                        principalTable: "programas_beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "planes_desembolso_programa",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    frecuencia = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                    destinatario = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                    fecha_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_fin = table.Column<DateOnly>(type: "date", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_planes_desembolso_programa", x => x.id);
                    table.CheckConstraint("ck_planes_desembolso_destinatario_valido", "destinatario IN ('BECARIO', 'INSTITUCION')");
                    table.CheckConstraint("ck_planes_desembolso_fechas_validas", "fecha_fin >= fecha_inicio");
                    table.CheckConstraint("ck_planes_desembolso_frecuencia_valida", "frecuencia IN ('MENSUAL', 'SEMESTRAL')");
                    table.ForeignKey(
                        name: "fk_planes_desembolso_programa_programa",
                        column: x => x.programa_beca_id,
                        principalSchema: "programas",
                        principalTable: "programas_beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cuotas_plan_desembolso",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plan_desembolso_programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_cuota = table.Column<int>(type: "integer", nullable: false),
                    fecha_programada = table.Column<DateOnly>(type: "date", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuotas_plan_desembolso", x => x.id);
                    table.CheckConstraint("ck_cuotas_plan_desembolso_monto_positivo", "monto > 0");
                    table.CheckConstraint("ck_cuotas_plan_desembolso_numero_positivo", "numero_cuota >= 1");
                    table.ForeignKey(
                        name: "fk_cuotas_plan_desembolso_plan",
                        column: x => x.plan_desembolso_programa_id,
                        principalSchema: "programas",
                        principalTable: "planes_desembolso_programa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_calendarios_academicos_programa_periodo",
                schema: "programas",
                table: "calendarios_academicos_programa",
                columns: new[] { "programa_beca_id", "periodo_academico_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_cuotas_plan_desembolso_plan_numero",
                schema: "programas",
                table: "cuotas_plan_desembolso",
                columns: new[] { "plan_desembolso_programa_id", "numero_cuota" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_planes_desembolso_programa_periodo",
                schema: "programas",
                table: "planes_desembolso_programa",
                columns: new[] { "programa_beca_id", "periodo_academico_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "calendarios_academicos_programa",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "cuotas_plan_desembolso",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "planes_desembolso_programa",
                schema: "programas");
        }
    }
}
