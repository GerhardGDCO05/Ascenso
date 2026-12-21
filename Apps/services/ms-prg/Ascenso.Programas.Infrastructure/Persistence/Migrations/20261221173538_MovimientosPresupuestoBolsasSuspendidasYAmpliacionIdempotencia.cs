using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MovimientosPresupuestoBolsasSuspendidasYAmpliacionIdempotencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_cupos_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.AddColumn<decimal>(
                name: "comprometido_becas_suspendidas",
                schema: "programas",
                table: "programas_beca",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0.00m);

            migrationBuilder.AddColumn<int>(
                name: "cupos_suspendidos",
                schema: "programas",
                table: "programas_beca",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "beca_id",
                schema: "programas",
                table: "movimientos_presupuestarios",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "clave_idempotencia",
                schema: "programas",
                table: "idempotencia_operaciones",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(128)",
                oldMaxLength: 128);

            migrationBuilder.CreateIndex(
                name: "ix_reservas_presupuestarias_estado_expira_en",
                schema: "programas",
                table: "reservas_presupuestarias",
                columns: new[] { "estado", "expira_en" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_comprometido_suspendidas_no_negativo",
                schema: "programas",
                table: "programas_beca",
                sql: "comprometido_becas_suspendidas >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_cupos_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "cupos_reservados + cupos_ocupados + cupos_suspendidos <= cupo_total");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_cupos_suspendidos_no_negativo",
                schema: "programas",
                table: "programas_beca",
                sql: "cupos_suspendidos >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "presupuesto_reservado + comprometido_becas_activas + comprometido_becas_suspendidas + presupuesto_ejecutado <= presupuesto_total_asignado");

            migrationBuilder.CreateIndex(
                name: "ix_movimiento_presupuestario_programa_beca",
                schema: "programas",
                table: "movimientos_presupuestarios",
                columns: new[] { "programa_beca_id", "beca_id", "fecha_movimiento" },
                descending: new[] { false, false, true },
                filter: "beca_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios",
                sql: "tipo_movimiento IN ('ASIGNACION_DONANTE', 'REAJUSTE_DONANTE', 'RESERVA_CUPO', 'CONFIRMACION_DESEMBOLSO', 'LIBERACION_RESERVA', 'CIERRE_PERIODO', 'CONFIRMACION_RESERVA', 'ACTIVACION_BECA', 'SUSPENSION_BECA', 'REANUDACION_BECA', 'REVOCACION_BECA', 'EXPIRACION_RESERVA')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_reservas_presupuestarias_estado_expira_en",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_comprometido_suspendidas_no_negativo",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_cupos_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_cupos_suspendidos_no_negativo",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropIndex(
                name: "ix_movimiento_presupuestario_programa_beca",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.DropColumn(
                name: "comprometido_becas_suspendidas",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropColumn(
                name: "cupos_suspendidos",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropColumn(
                name: "beca_id",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.AlterColumn<string>(
                name: "clave_idempotencia",
                schema: "programas",
                table: "idempotencia_operaciones",
                type: "character varying(128)",
                maxLength: 128,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_cupos_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "cupos_reservados + cupos_ocupados <= cupo_total");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "presupuesto_reservado + comprometido_becas_activas + presupuesto_ejecutado <= presupuesto_total_asignado");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios",
                sql: "tipo_movimiento IN ('ASIGNACION_DONANTE', 'REAJUSTE_DONANTE', 'RESERVA_CUPO', 'CONFIRMACION_DESEMBOLSO', 'LIBERACION_RESERVA', 'CIERRE_PERIODO', 'CONFIRMACION_RESERVA', 'ACTIVACION_BECA')");
        }
    }
}
