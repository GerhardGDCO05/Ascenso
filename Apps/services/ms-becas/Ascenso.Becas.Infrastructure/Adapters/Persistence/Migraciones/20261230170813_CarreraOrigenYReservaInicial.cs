using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class CarreraOrigenYReservaInicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "monto_reservado_inicial",
                schema: "becas",
                table: "oferta_beca",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "carrera_id",
                schema: "becas",
                table: "beca",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "monto_reservado_inicial",
                schema: "becas",
                table: "oferta_beca");

            migrationBuilder.DropColumn(
                name: "carrera_id",
                schema: "becas",
                table: "beca");
        }
    }
}
