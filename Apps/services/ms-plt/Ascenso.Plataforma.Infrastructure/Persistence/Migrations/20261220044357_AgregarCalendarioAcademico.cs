using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarCalendarioAcademico : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "periodos_academicos",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                orden_secuencia = table.Column<int>(type: "integer", nullable: false),
                fecha_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                fecha_fin = table.Column<DateOnly>(type: "date", nullable: false),
                estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                es_actual = table.Column<bool>(type: "boolean", nullable: false),
                motivo_ultima_extension = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_periodos_academicos", x => x.id);
                table.CheckConstraint("ck_periodos_academicos_orden_positivo", "orden_secuencia > 0");
                table.CheckConstraint("ck_periodos_academicos_rango_fechas", "fecha_inicio < fecha_fin");
            });

        migrationBuilder.CreateIndex(
            name: "ux_periodos_academicos_codigo",
            schema: "plataforma",
            table: "periodos_academicos",
            column: "codigo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_periodos_academicos_orden_secuencia",
            schema: "plataforma",
            table: "periodos_academicos",
            column: "orden_secuencia",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_periodos_academicos_unico_actual",
            schema: "plataforma",
            table: "periodos_academicos",
            column: "es_actual",
            unique: true,
            filter: "es_actual = true");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "periodos_academicos",
            schema: "plataforma");
    }
}
