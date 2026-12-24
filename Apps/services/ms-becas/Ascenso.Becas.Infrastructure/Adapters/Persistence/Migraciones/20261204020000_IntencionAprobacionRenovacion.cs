using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261204020000_IntencionAprobacionRenovacion")]
public sealed class IntencionAprobacionRenovacion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            CREATE TABLE becas.intencion_aprobacion_renovacion (
                solicitud_id uuid PRIMARY KEY,
                beca_id uuid NOT NULL,
                payload jsonb NOT NULL,
                reserva_id uuid NULL,
                reserva_confirmada boolean NOT NULL DEFAULT false,
                reserva_activada boolean NOT NULL DEFAULT false,
                creado_en timestamptz NOT NULL
            );
            CREATE INDEX ix_intencion_aprobacion_renovacion_beca
                ON becas.intencion_aprobacion_renovacion (beca_id);
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("DROP TABLE becas.intencion_aprobacion_renovacion;");
}
