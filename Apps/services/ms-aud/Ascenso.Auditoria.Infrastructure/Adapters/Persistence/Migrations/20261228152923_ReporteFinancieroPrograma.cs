using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReporteFinancieroPrograma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "corte_financiero",
                schema: "audit",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    fecha_corte = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    periodo_academico_id = table.Column<string>(type: "text", nullable: false),
                    moneda = table.Column<string>(type: "text", nullable: false),
                    tipo_operacion = table.Column<string>(type: "text", nullable: false),
                    tipo_cierre = table.Column<string>(type: "text", nullable: true),
                    monto = table.Column<decimal>(type: "numeric", nullable: false),
                    presupuesto_total_asignado = table.Column<decimal>(type: "numeric", nullable: false),
                    monto_desembolsado_ejecutado = table.Column<decimal>(type: "numeric", nullable: false),
                    comprometido_ofertas_pendientes = table.Column<decimal>(type: "numeric", nullable: false),
                    comprometido_becas_activas = table.Column<decimal>(type: "numeric", nullable: false),
                    comprometido_becas_suspendidas = table.Column<decimal>(type: "numeric", nullable: false),
                    reservas_renovacion_en_curso = table.Column<decimal>(type: "numeric", nullable: false),
                    presupuesto_disponible = table.Column<decimal>(type: "numeric", nullable: false),
                    ofertas_pendientes = table.Column<int>(type: "integer", nullable: false),
                    becas_activas = table.Column<int>(type: "integer", nullable: false),
                    becas_suspendidas = table.Column<int>(type: "integer", nullable: false),
                    reservas_renovacion = table.Column<int>(type: "integer", nullable: false),
                    cupo_total = table.Column<int>(type: "integer", nullable: false),
                    cupos_ocupados_activos = table.Column<int>(type: "integer", nullable: false),
                    cupos_suspendidos = table.Column<int>(type: "integer", nullable: false),
                    cupos_retenidos_en_ofertas = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_corte_financiero", x => x.evento_id);
                });

            migrationBuilder.CreateTable(
                name: "exportacion_financiera",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    generado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    generada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    hash_archivo_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exportacion_financiera", x => x.id);
                    table.ForeignKey(
                        name: "FK_exportacion_financiera_corte_financiero_evento_id",
                        column: x => x.evento_id,
                        principalSchema: "audit",
                        principalTable: "corte_financiero",
                        principalColumn: "evento_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_corte_financiero_programa_beca_id_periodo_academico_id_tipo~",
                schema: "audit",
                table: "corte_financiero",
                columns: new[] { "programa_beca_id", "periodo_academico_id", "tipo_operacion" });

            migrationBuilder.CreateIndex(
                name: "IX_corte_financiero_programa_beca_id_version",
                schema: "audit",
                table: "corte_financiero",
                columns: new[] { "programa_beca_id", "version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exportacion_financiera_evento_id",
                schema: "audit",
                table: "exportacion_financiera",
                column: "evento_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "exportacion_financiera",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "corte_financiero",
                schema: "audit");
        }
    }
}
