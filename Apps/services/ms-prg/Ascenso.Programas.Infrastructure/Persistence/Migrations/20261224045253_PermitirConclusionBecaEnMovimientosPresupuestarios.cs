using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PermitirConclusionBecaEnMovimientosPresupuestarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios",
                sql: "tipo_movimiento IN ('ASIGNACION_DONANTE', 'REAJUSTE_DONANTE', 'RESERVA_CUPO', 'CONFIRMACION_DESEMBOLSO', 'LIBERACION_RESERVA', 'CIERRE_PERIODO', 'CONFIRMACION_RESERVA', 'ACTIVACION_BECA', 'SUSPENSION_BECA', 'REANUDACION_BECA', 'REVOCACION_BECA', 'EXPIRACION_RESERVA', 'CONCLUSION_BECA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios",
                sql: "tipo_movimiento IN ('ASIGNACION_DONANTE', 'REAJUSTE_DONANTE', 'RESERVA_CUPO', 'CONFIRMACION_DESEMBOLSO', 'LIBERACION_RESERVA', 'CIERRE_PERIODO', 'CONFIRMACION_RESERVA', 'ACTIVACION_BECA', 'SUSPENSION_BECA', 'REANUDACION_BECA', 'REVOCACION_BECA', 'EXPIRACION_RESERVA')");
        }
    }
}
