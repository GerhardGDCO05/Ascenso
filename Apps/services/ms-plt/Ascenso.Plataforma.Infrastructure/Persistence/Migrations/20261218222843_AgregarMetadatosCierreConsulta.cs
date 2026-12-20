using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarMetadatosCierreConsulta : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "fecha_cierre_utc",
            schema: "plataforma",
            table: "consultas",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "nota_interna_cierre",
            schema: "plataforma",
            table: "consultas",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "usuario_cierre_id",
            schema: "plataforma",
            table: "consultas",
            type: "uuid",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "fecha_cierre_utc",
            schema: "plataforma",
            table: "consultas");

        migrationBuilder.DropColumn(
            name: "nota_interna_cierre",
            schema: "plataforma",
            table: "consultas");

        migrationBuilder.DropColumn(
            name: "usuario_cierre_id",
            schema: "plataforma",
            table: "consultas");
    }
}
