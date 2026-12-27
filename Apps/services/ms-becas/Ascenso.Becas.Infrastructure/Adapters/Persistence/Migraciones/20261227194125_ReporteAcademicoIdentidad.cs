using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class ReporteAcademicoIdentidad : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE becas.reporte_academico
                    ADD COLUMN IF NOT EXISTS "PostulanteEstudianteId" uuid,
                    ADD COLUMN IF NOT EXISTS "ProgramaBecaId" uuid;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE becas.reporte_academico
                    DROP COLUMN IF EXISTS "PostulanteEstudianteId",
                    DROP COLUMN IF EXISTS "ProgramaBecaId";
                """);
        }
    }
}
