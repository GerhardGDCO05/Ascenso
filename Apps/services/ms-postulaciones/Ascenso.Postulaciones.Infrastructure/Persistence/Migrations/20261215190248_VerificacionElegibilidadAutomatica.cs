using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class VerificacionElegibilidadAutomatica : Migration
{
    private static readonly string[] _columnasPostulacionFecha = ["postulacion_id", "fecha_verificacion"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateOnly>(
            name: "fecha_nacimiento",
            schema: "postulaciones",
            table: "postulantes",
            type: "date",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "verificaciones_elegibilidad",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                resultado = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                es_elegible = table.Column<bool>(type: "boolean", nullable: false),
                motivo_no_elegibilidad = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                anulada_por_coordinador = table.Column<bool>(type: "boolean", nullable: false),
                coordinador_anulador_id = table.Column<Guid>(type: "uuid", nullable: true),
                justificacion_anulacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                fecha_anulacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                fecha_verificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_verificaciones_elegibilidad", x => x.id);
                table.CheckConstraint("ck_verificaciones_elegibilidad_resultado_valido", "resultado IN ('ELEGIBLE', 'NO_ELEGIBLE')");
                table.ForeignKey(
                    name: "fk_verificaciones_elegibilidad_postulaciones",
                    column: x => x.postulacion_id,
                    principalSchema: "postulaciones",
                    principalTable: "postulaciones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "detalles_reglas_evaluadas",
            schema: "postulaciones",
            columns: table => new
            {
                codigo_regla = table.Column<string>(type: "varchar", maxLength: 40, nullable: false),
                verificacion_elegibilidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                cumple = table.Column<bool>(type: "boolean", nullable: false),
                es_excluyente = table.Column<bool>(type: "boolean", nullable: false),
                valor_esperado = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                valor_obtenido = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                mensaje = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_detalles_reglas_evaluadas", x => new { x.verificacion_elegibilidad_id, x.codigo_regla });
                table.CheckConstraint("ck_detalles_reglas_evaluadas_codigo_valido", "codigo_regla IN ('UNIVERSIDAD_CONVENIO_VIGENTE', 'CARRERA_ELEGIBLE', 'CONDICION_ACADEMICA', 'PROMEDIO_MINIMO', 'EDAD_RANGO', 'TOPE_INGRESO_FAMILIAR', 'NO_DOBLE_BENEFICIO')");
                table.ForeignKey(
                    name: "fk_detalles_reglas_evaluadas_verificaciones",
                    column: x => x.verificacion_elegibilidad_id,
                    principalSchema: "postulaciones",
                    principalTable: "verificaciones_elegibilidad",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_verificaciones_elegibilidad_postulacion_fecha",
            schema: "postulaciones",
            table: "verificaciones_elegibilidad",
            columns: _columnasPostulacionFecha);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "detalles_reglas_evaluadas",
            schema: "postulaciones");

        migrationBuilder.DropTable(
            name: "verificaciones_elegibilidad",
            schema: "postulaciones");

        migrationBuilder.DropColumn(
            name: "fecha_nacimiento",
            schema: "postulaciones",
            table: "postulantes");
    }
}
