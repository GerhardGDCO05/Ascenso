using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarAutorizacionesOtp : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "autorizaciones_otp",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                operacion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                recurso_tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                recurso_id = table.Column<Guid>(type: "uuid", nullable: false),
                huella_payload = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                huella_vinculacion = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                codigo_hash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                canal = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                fecha_generacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                fecha_expiracion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                fecha_consumo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                intentos_fallidos = table.Column<int>(type: "integer", nullable: false),
                max_intentos = table.Column<int>(type: "integer", nullable: false),
                bloqueado_hasta = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ip_solicitud = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                recibo_consumo_id = table.Column<Guid>(type: "uuid", nullable: true),
                clave_idempotencia = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_autorizaciones_otp", x => x.id);
                table.CheckConstraint("ck_autorizaciones_otp_bloqueo_fecha", "(estado <> 'BLOQUEADA') OR (bloqueado_hasta IS NOT NULL)");
                table.CheckConstraint("ck_autorizaciones_otp_canal", "canal IN ('CORREO_ELECTRONICO')");
                table.CheckConstraint("ck_autorizaciones_otp_consumo_completo", "(estado <> 'CONSUMIDA') OR (recibo_consumo_id IS NOT NULL AND clave_idempotencia IS NOT NULL AND fecha_consumo IS NOT NULL)");
                table.CheckConstraint("ck_autorizaciones_otp_estado", "estado IN ('PENDIENTE', 'CONSUMIDA', 'EXPIRADA', 'BLOQUEADA')");
                table.CheckConstraint("ck_autorizaciones_otp_intentos", "intentos_fallidos >= 0 AND max_intentos > 0");
                table.CheckConstraint("ck_autorizaciones_otp_operacion", "operacion IN ('CONFIRMAR_DESEMBOLSO', 'REVOCAR_BECA', 'MODIFICAR_DATOS_PAGO')");
            });

        migrationBuilder.CreateIndex(
            name: "ix_autorizaciones_otp_usuario_bloqueo",
            schema: "plataforma",
            table: "autorizaciones_otp",
            columns: ["usuario_id", "bloqueado_hasta"]);

        migrationBuilder.CreateIndex(
            name: "ux_autorizaciones_otp_clave_idempotencia",
            schema: "plataforma",
            table: "autorizaciones_otp",
            column: "clave_idempotencia",
            unique: true,
            filter: "clave_idempotencia IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "autorizaciones_otp",
            schema: "plataforma");
    }
}
