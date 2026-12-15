using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class HistorialEstadoPostulacionAnulacion : Migration
{
    private static readonly string[] _columnasPostulacionFecha = ["postulacion_id", "fecha_cambio"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "historial_estados_postulacion",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                estado_anterior = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                estado_nuevo = table.Column<string>(type: "varchar", maxLength: 30, nullable: false),
                motivo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                fecha_cambio = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_historial_estados_postulacion", x => x.id);
                table.CheckConstraint("ck_historial_estados_postulacion_estado_anterior_valido", "estado_anterior IN ('RECIBIDA', 'EN_VERIFICACION', 'EN_EVALUACION', 'NO_ELEGIBLE', 'OTORGADA', 'RECHAZADA', 'RETIRADA')");
                table.CheckConstraint("ck_historial_estados_postulacion_estado_nuevo_valido", "estado_nuevo IN ('RECIBIDA', 'EN_VERIFICACION', 'EN_EVALUACION', 'NO_ELEGIBLE', 'OTORGADA', 'RECHAZADA', 'RETIRADA')");
                table.ForeignKey(
                    name: "fk_historial_estados_postulacion_postulaciones",
                    column: x => x.postulacion_id,
                    principalSchema: "postulaciones",
                    principalTable: "postulaciones",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_historial_estados_postulacion_postulacion_fecha",
            schema: "postulaciones",
            table: "historial_estados_postulacion",
            columns: _columnasPostulacionFecha);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "historial_estados_postulacion",
            schema: "postulaciones");
    }
}
