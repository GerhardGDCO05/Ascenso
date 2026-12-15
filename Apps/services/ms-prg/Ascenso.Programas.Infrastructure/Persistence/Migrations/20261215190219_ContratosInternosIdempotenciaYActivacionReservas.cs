using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ContratosInternosIdempotenciaYActivacionReservas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_reserva_presupuestaria_estado_valido",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios");

            migrationBuilder.AddColumn<int>(
                name: "cupos",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expira_en",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "timestamptz",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.Sql(
                "UPDATE programas.reservas_presupuestarias SET expira_en = fecha_reserva + INTERVAL '5 minutes' WHERE expira_en < fecha_reserva;");

            migrationBuilder.AddColumn<string>(
                name: "tipo_reserva",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "varchar",
                maxLength: 20,
                nullable: false,
                defaultValue: "OFERTA_BECA");

            migrationBuilder.AddColumn<decimal>(
                name: "comprometido_becas_activas",
                schema: "programas",
                table: "programas_beca",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0.00m);

            migrationBuilder.CreateTable(
                name: "idempotencia_operaciones",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave_idempotencia = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    operacion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    huella_payload = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    estado_http = table.Column<int>(type: "integer", nullable: false),
                    respuesta_json = table.Column<string>(type: "jsonb", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_idempotencia_operaciones", x => x.id);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_reserva_presupuestaria_cupos_no_negativo",
                schema: "programas",
                table: "reservas_presupuestarias",
                sql: "cupos >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reserva_presupuestaria_estado_valido",
                schema: "programas",
                table: "reservas_presupuestarias",
                sql: "estado IN ('RESERVADA', 'CONFIRMADA', 'LIBERADA', 'ACTIVADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reserva_presupuestaria_tipo_valido",
                schema: "programas",
                table: "reservas_presupuestarias",
                sql: "tipo_reserva IN ('OFERTA_BECA', 'RENOVACION')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_comprometido_activas_no_negativo",
                schema: "programas",
                table: "programas_beca",
                sql: "comprometido_becas_activas >= 0");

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

            migrationBuilder.CreateIndex(
                name: "ix_idempotencia_operaciones_fecha_creacion",
                schema: "programas",
                table: "idempotencia_operaciones",
                column: "fecha_creacion");

            migrationBuilder.CreateIndex(
                name: "ux_idempotencia_operaciones_clave_operacion",
                schema: "programas",
                table: "idempotencia_operaciones",
                columns: new[] { "clave_idempotencia", "operacion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "idempotencia_operaciones",
                schema: "programas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reserva_presupuestaria_cupos_no_negativo",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reserva_presupuestaria_estado_valido",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropCheckConstraint(
                name: "ck_reserva_presupuestaria_tipo_valido",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropCheckConstraint(
                name: "ck_programa_beca_comprometido_activas_no_negativo",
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

            migrationBuilder.DropColumn(
                name: "cupos",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropColumn(
                name: "expira_en",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropColumn(
                name: "tipo_reserva",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropColumn(
                name: "comprometido_becas_activas",
                schema: "programas",
                table: "programas_beca");

            migrationBuilder.AddCheckConstraint(
                name: "ck_reserva_presupuestaria_estado_valido",
                schema: "programas",
                table: "reservas_presupuestarias",
                sql: "estado IN ('RESERVADA', 'CONFIRMADA', 'LIBERADA')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_programa_beca_presupuesto_dentro_de_limite",
                schema: "programas",
                table: "programas_beca",
                sql: "presupuesto_reservado + presupuesto_ejecutado <= presupuesto_total_asignado");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_presupuestario_tipo_valido",
                schema: "programas",
                table: "movimientos_presupuestarios",
                sql: "tipo_movimiento IN ('ASIGNACION_DONANTE', 'REAJUSTE_DONANTE', 'RESERVA_CUPO', 'CONFIRMACION_DESEMBOLSO', 'LIBERACION_RESERVA', 'CIERRE_PERIODO')");
        }
    }
}
