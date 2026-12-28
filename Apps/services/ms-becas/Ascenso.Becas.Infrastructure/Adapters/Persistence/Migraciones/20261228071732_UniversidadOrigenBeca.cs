using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class UniversidadOrigenBeca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "universidad_aliada_id",
                schema: "becas",
                table: "beca",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "universidad_aliada_id",
                schema: "becas",
                table: "beca");
        }
    }
}
