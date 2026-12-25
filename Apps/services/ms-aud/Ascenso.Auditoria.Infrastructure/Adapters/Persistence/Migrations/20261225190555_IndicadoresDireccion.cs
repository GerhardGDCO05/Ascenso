using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Auditoria.Infrastructure.Adapters.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class IndicadoresDireccion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "estado_beca_indicador",
                schema: "audit",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_estudiante_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado_beca = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    fue_activada = table.Column<bool>(type: "boolean", nullable: false),
                    en_riesgo_incumplimiento = table.Column<bool>(type: "boolean", nullable: false),
                    ultimo_motivo_riesgo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    fecha_ultimo_estado_beca_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fecha_ultima_senial_riesgo_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_estado_beca_indicador", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "estado_postulacion_indicador",
                schema: "audit",
                columns: table => new
                {
                    clave_postulacion = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_estudiante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado_actual = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    fecha_ultimo_evento_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_estado_postulacion_indicador", x => x.clave_postulacion);
                });

            migrationBuilder.CreateTable(
                name: "evento_procesado_indicador",
                schema: "audit",
                columns: table => new
                {
                    evento_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_evento = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    fecha_procesamiento_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evento_procesado_indicador", x => x.evento_origen_id);
                });

            migrationBuilder.CreateTable(
                name: "indicador_direccion",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulantes_recibidos = table.Column<int>(type: "integer", nullable: false),
                    postulantes_activos_ciclo = table.Column<int>(type: "integer", nullable: false),
                    becas_activadas = table.Column<int>(type: "integer", nullable: false),
                    tasa_aprobacion_porcentaje = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    becarios_en_riesgo_incumplimiento = table.Column<int>(type: "integer", nullable: false),
                    ultima_actualizacion_tiempo_real = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_indicador_direccion", x => x.id);
                    table.CheckConstraint("ck_indicador_direccion_becarios_riesgo_no_negativo", "becarios_en_riesgo_incumplimiento >= 0");
                    table.CheckConstraint("ck_indicador_direccion_becas_activadas_no_negativo", "becas_activadas >= 0");
                    table.CheckConstraint("ck_indicador_direccion_postulantes_activos_no_negativo", "postulantes_activos_ciclo >= 0");
                    table.CheckConstraint("ck_indicador_direccion_postulantes_recibidos_no_negativo", "postulantes_recibidos >= 0");
                    table.CheckConstraint("ck_indicador_direccion_tasa_rango", "tasa_aprobacion_porcentaje BETWEEN 0 AND 100");
                });

            migrationBuilder.CreateTable(
                name: "indicador_direccion_presupuesto",
                schema: "audit",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    indicador_direccion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    moneda = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    presupuesto_gestionado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    presupuesto_ejecutado = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    presupuesto_comprometido = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    presupuesto_disponible = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ultima_actualizacion_tiempo_real = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_indicador_direccion_presupuesto", x => x.id);
                    table.CheckConstraint("ck_indicador_presupuesto_comprometido_no_negativo", "presupuesto_comprometido >= 0");
                    table.CheckConstraint("ck_indicador_presupuesto_disponible_no_negativo", "presupuesto_disponible >= 0");
                    table.CheckConstraint("ck_indicador_presupuesto_ejecutado_no_negativo", "presupuesto_ejecutado >= 0");
                    table.CheckConstraint("ck_indicador_presupuesto_gestionado_no_negativo", "presupuesto_gestionado >= 0");
                    table.CheckConstraint("ck_indicador_presupuesto_moneda_iso", "moneda ~ '^[A-Z]{3}$'");
                    table.ForeignKey(
                        name: "fk_indicador_direccion_presupuesto_indicador",
                        column: x => x.indicador_direccion_id,
                        principalSchema: "audit",
                        principalTable: "indicador_direccion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_estado_beca_indicador_programa_periodo",
                schema: "audit",
                table: "estado_beca_indicador",
                columns: ["programa_beca_id", "periodo_academico_id"]);

            migrationBuilder.CreateIndex(
                name: "ix_estado_postulacion_indicador_programa_periodo_postulante",
                schema: "audit",
                table: "estado_postulacion_indicador",
                columns: ["programa_beca_id", "periodo_academico_id", "postulante_estudiante_id"]);

            migrationBuilder.CreateIndex(
                name: "ix_indicador_direccion_periodo_programa",
                schema: "audit",
                table: "indicador_direccion",
                columns: ["periodo_academico_id", "programa_beca_id"]);

            migrationBuilder.CreateIndex(
                name: "ux_indicador_direccion_programa_periodo",
                schema: "audit",
                table: "indicador_direccion",
                columns: ["programa_beca_id", "periodo_academico_id"],
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_indicador_direccion_presupuesto_indicador_moneda",
                schema: "audit",
                table: "indicador_direccion_presupuesto",
                columns: ["indicador_direccion_id", "moneda"]);

            migrationBuilder.CreateIndex(
                name: "ux_indicador_direccion_presupuesto_programa_periodo_moneda",
                schema: "audit",
                table: "indicador_direccion_presupuesto",
                columns: ["programa_beca_id", "periodo_academico_id", "moneda"],
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "estado_beca_indicador",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "estado_postulacion_indicador",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "evento_procesado_indicador",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "indicador_direccion_presupuesto",
                schema: "audit");

            migrationBuilder.DropTable(
                name: "indicador_direccion",
                schema: "audit");
        }
    }
}
