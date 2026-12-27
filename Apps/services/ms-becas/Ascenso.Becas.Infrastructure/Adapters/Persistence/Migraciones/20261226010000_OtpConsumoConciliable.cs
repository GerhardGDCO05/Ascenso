using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Becas.Infrastructure.Adapters.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261226010000_OtpConsumoConciliable")]
public sealed class OtpConsumoConciliable : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            UPDATE becas.intencion_movimiento_financiero
            SET payload = CASE
                WHEN jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                    THEN jsonb_set(payload,
                        '{confirmacionDesembolso,otpIntentado}', 'true'::jsonb, true)
                WHEN jsonb_typeof(payload->'revocacion') = 'object'
                    THEN jsonb_set(payload,
                        '{revocacion,otpIntentado}', 'true'::jsonb, true)
                ELSE payload
            END
            WHERE jsonb_typeof(payload->'confirmacionDesembolso') = 'object'
                OR jsonb_typeof(payload->'revocacion') = 'object';

            ALTER TABLE becas.intento_revocacion_academica
                ADD COLUMN clave_idempotencia text,
                ADD COLUMN huella_payload character(64),
                ADD COLUMN huella_vinculacion character(64),
                ADD COLUMN otp_intentado boolean NOT NULL DEFAULT true,
                ADD COLUMN recibo_consumo_id uuid,
                ADD COLUMN fecha_consumo_utc timestamptz,
                ADD COLUMN correlacion_id uuid;

            UPDATE becas.intento_revocacion_academica
            SET clave_idempotencia = 'otp-' || replace(autorizacion_otp_id::text, '-', ''),
                huella_payload = repeat('0', 64),
                huella_vinculacion = repeat('0', 64),
                correlacion_id = gen_random_uuid();

            ALTER TABLE becas.intento_revocacion_academica
                ALTER COLUMN clave_idempotencia SET NOT NULL,
                ALTER COLUMN huella_payload SET NOT NULL,
                ALTER COLUMN huella_vinculacion SET NOT NULL,
                ALTER COLUMN correlacion_id SET NOT NULL;

            CREATE UNIQUE INDEX ux_intento_revocacion_academica_clave
                ON becas.intento_revocacion_academica (clave_idempotencia);
            CREATE INDEX ix_intento_revocacion_academica_pendiente
                ON becas.intento_revocacion_academica (reporte_id)
                WHERE otp_intentado = true;
            """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            DROP INDEX becas.ix_intento_revocacion_academica_pendiente;
            DROP INDEX becas.ux_intento_revocacion_academica_clave;
            ALTER TABLE becas.intento_revocacion_academica
                DROP COLUMN correlacion_id,
                DROP COLUMN fecha_consumo_utc,
                DROP COLUMN recibo_consumo_id,
                DROP COLUMN otp_intentado,
                DROP COLUMN huella_vinculacion,
                DROP COLUMN huella_payload,
                DROP COLUMN clave_idempotencia;
            """);
}
