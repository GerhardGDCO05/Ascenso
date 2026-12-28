using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarReservasRenovacionEnCurso : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.AddColumn<decimal>(
                name: "reservas_renovacion_en_curso",
                schema: "programas",
                table: "programas_beca",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0.00m);

            migrationBuilder.Sql(
                """
                UPDATE programas.programas_beca p
                SET reservas_renovacion_en_curso = LEAST(p.presupuesto_reservado, r.total_renovacion),
                    presupuesto_reservado = GREATEST(0.00, p.presupuesto_reservado - r.total_renovacion)
                FROM (
                    SELECT programa_beca_id, COALESCE(SUM(monto), 0.00) AS total_renovacion
                    FROM programas.reservas_presupuestarias
                    WHERE tipo_reserva = 'RENOVACION'
                      AND estado IN ('RESERVADA', 'CONFIRMADA')
                    GROUP BY programa_beca_id
                ) r
                WHERE p.id = r.programa_beca_id;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "presupuesto_reservado + reservas_renovacion_en_curso + comprometido_becas_activas + comprometido_becas_suspendidas + presupuesto_ejecutado <= presupuesto_total_asignado");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_reservas_renovacion_no_negativo",
                schema: "programas",
                table: "programas_beca",
                sql: "reservas_renovacion_en_curso >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_reservas_renovacion_no_negativo",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.Sql(
                """
                UPDATE programas.programas_beca
                SET presupuesto_reservado = presupuesto_reservado + reservas_renovacion_en_curso
                WHERE reservas_renovacion_en_curso > 0;
                """);

            migrationBuilder.DropColumn(
                name: "reservas_renovacion_en_curso",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "presupuesto_reservado + comprometido_becas_activas + comprometido_becas_suspendidas + presupuesto_ejecutado <= presupuesto_total_asignado");
        }
    }
}
