using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class BorradoresPostulacion : Migration
{
    private static readonly string[] _columnasIndicePostulanteConvocatoria = ["postulante_id", "convocatoria_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "borradores_postulacion",
            schema: "postulaciones",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                convocatoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                estado = table.Column<string>(type: "varchar", maxLength: 20, nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_borradores_postulacion", x => x.id);
                table.CheckConstraint("ck_borradores_postulacion_estado_valido", "estado IN ('EN_PROGRESO', 'ENVIADO', 'DESCARTADO')");
                table.ForeignKey(
                    name: "fk_borradores_postulacion_postulantes",
                    column: x => x.postulante_id,
                    principalSchema: "postulaciones",
                    principalTable: "postulantes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ux_borradores_postulacion_postulante_convocatoria",
            schema: "postulaciones",
            table: "borradores_postulacion",
            columns: _columnasIndicePostulanteConvocatoria,
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "borradores_postulacion",
            schema: "postulaciones");
    }
}
