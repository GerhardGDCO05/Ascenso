using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VincularReservasContinuidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "beca_anterior_id",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "beca_id",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "reserva_anterior_id",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "saldo_anterior",
                schema: "programas",
                table: "reservas_presupuestarias",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "beca_anterior_id",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropColumn(
                name: "beca_id",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropColumn(
                name: "reserva_anterior_id",
                schema: "programas",
                table: "reservas_presupuestarias");

            migrationBuilder.DropColumn(
                name: "saldo_anterior",
                schema: "programas",
                table: "reservas_presupuestarias");
        }
    }
}
