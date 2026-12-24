using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261204010000_IntencionMovimientoFinanciero")]
public sealed class IntencionMovimientoFinanciero : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            CREATE TABLE becas.intencion_movimiento_financiero (
                clave_idempotencia text PRIMARY KEY,
                beca_id uuid NOT NULL,
                payload jsonb NOT NULL,
                creado_en timestamptz NOT NULL
            );
            CREATE INDEX ix_intencion_movimiento_financiero_beca
                ON becas.intencion_movimiento_financiero (beca_id);
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("DROP TABLE becas.intencion_movimiento_financiero;");
}
