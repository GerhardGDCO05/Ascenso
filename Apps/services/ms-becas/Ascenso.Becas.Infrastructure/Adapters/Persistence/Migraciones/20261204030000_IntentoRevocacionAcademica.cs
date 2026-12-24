using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261204030000_IntentoRevocacionAcademica")]
public sealed class IntentoRevocacionAcademica : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            CREATE TABLE becas.intento_revocacion_academica (
                reporte_id uuid PRIMARY KEY,
                beca_id uuid NOT NULL,
                autorizacion_otp_id uuid NOT NULL,
                usuario_id uuid NOT NULL,
                creado_en timestamptz NOT NULL
            );
            CREATE INDEX ix_intento_revocacion_academica_beca
                ON becas.intento_revocacion_academica (beca_id);
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("DROP TABLE becas.intento_revocacion_academica;");
}
