using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class RetirarCatalogosEspejo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nombre_programa_snapshot",
                schema: "becas",
                table: "beca",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            // La proyección vigente solo puede respaldar un snapshot legado si no fue
            // actualizada después de la creación de la beca. Los demás quedan sin nombre.
            migrationBuilder.Sql("""
                UPDATE becas.beca AS beca
                SET nombre_programa_snapshot = programa.nombre
                FROM becas.programa_beca_ref AS programa
                WHERE beca.programa_beca_id = programa.programa_beca_id
                  AND beca.nombre_programa_snapshot IS NULL
                  AND programa.occurred_at <= beca.fecha_creacion
                  AND programa.fecha_ultima_actualizacion <= beca.fecha_creacion;
                """);

            migrationBuilder.DropTable(
                name: "convenio_ref",
                schema: "becas");

            migrationBuilder.DropTable(
                name: "costo_matricula_ref",
                schema: "becas");

            migrationBuilder.DropTable(
                name: "programa_beca_ref",
                schema: "becas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "nombre_programa_snapshot",
                schema: "becas",
                table: "beca");

            migrationBuilder.CreateTable(
                name: "convenio_ref",
                schema: "becas",
                columns: table => new
                {
                    universidad_aliada_id = table.Column<Guid>(type: "uuid", nullable: false),
                    convenio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    fecha_fin = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_ultima_actualizacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ultimo_evento_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_convenio_ref", x => x.universidad_aliada_id);
                });

            migrationBuilder.CreateTable(
                name: "costo_matricula_ref",
                schema: "becas",
                columns: table => new
                {
                    costo_matricula_referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    fecha_ultima_actualizacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    fecha_vigencia_desde = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_vigencia_hasta = table.Column<DateOnly>(type: "date", nullable: true),
                    moneda = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    monto_referencia_matricula = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    numero_version = table.Column<int>(type: "integer", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ultimo_evento_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_costo_matricula_ref", x => x.costo_matricula_referencia_id);
                    table.CheckConstraint("ck_costo_matricula_ref_fechas_coherentes", "fecha_vigencia_hasta IS NULL OR fecha_vigencia_hasta >= fecha_vigencia_desde");
                    table.CheckConstraint("ck_costo_matricula_ref_monto_no_negativo", "monto_referencia_matricula >= 0");
                    table.CheckConstraint("ck_costo_matricula_ref_version_valida", "numero_version > 0");
                });

            migrationBuilder.CreateTable(
                name: "programa_beca_ref",
                schema: "becas",
                columns: table => new
                {
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    duracion_periodos = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    fecha_ultima_actualizacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    permite_acumulacion = table.Column<bool>(type: "boolean", nullable: false),
                    requiere_compromiso_firmado = table.Column<bool>(type: "boolean", nullable: false),
                    ultimo_evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    condiciones_permanencia_consecuencia_incumplimiento = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                    condiciones_permanencia_horas_servicio_por_periodo = table.Column<int>(type: "integer", nullable: false),
                    condiciones_permanencia_materias_minimas_aprobadas = table.Column<int>(type: "integer", nullable: false),
                    condiciones_permanencia_maximo_materias_reprobadas = table.Column<int>(type: "integer", nullable: false),
                    condiciones_permanencia_promedio_minimo_renovacion = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    politica_cobertura_modalidad = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                    politica_cobertura_moneda = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    politica_cobertura_monto_fijo_periodo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    politica_cobertura_porcentaje = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_programa_beca_ref", x => x.programa_beca_id);
                    table.CheckConstraint("ck_programa_beca_ref_cobertura_modalidad_valida", "politica_cobertura_modalidad IN ('TOTAL', 'PARCIAL', 'MONTO_FIJO')");
                    table.CheckConstraint("ck_programa_beca_ref_cobertura_porcentaje_valido", "politica_cobertura_porcentaje >= 0 AND politica_cobertura_porcentaje <= 100");
                    table.CheckConstraint("ck_programa_beca_ref_condiciones_validas", "condiciones_permanencia_promedio_minimo_renovacion >= 0\nAND condiciones_permanencia_promedio_minimo_renovacion <= 20\nAND condiciones_permanencia_materias_minimas_aprobadas >= 0\nAND condiciones_permanencia_maximo_materias_reprobadas >= 0\nAND condiciones_permanencia_horas_servicio_por_periodo >= 0\nAND condiciones_permanencia_consecuencia_incumplimiento IN ('LLAMADO_ATENCION', 'SUSPENSION', 'REVOCACION')");
                    table.CheckConstraint("ck_programa_beca_ref_duracion_valida", "duracion_periodos > 0");
                    table.CheckConstraint("ck_programa_beca_ref_montos_no_negativos", "politica_cobertura_monto_fijo_periodo >= 0");
                });
        }
    }
}
