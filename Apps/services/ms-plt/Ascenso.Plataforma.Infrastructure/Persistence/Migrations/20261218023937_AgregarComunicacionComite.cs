using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarComunicacionComite : Migration
{
    private static readonly string[] _columnasFkInbox = ["MessageId", "ConsumerId"];
    private static readonly string[] _columnasUxConfigRecordatorio = ["programa_beca_id", "tipo_plazo"];
    private static readonly string[] _columnasIxBandejaNotificaciones = ["usuario_destinatario_id", "leida", "fecha_creacion"];
    private static readonly bool[] _ordenIxBandejaNotificaciones = [false, false, true];
    private static readonly string[] _columnasIxOutboxInboxSeq = ["InboxMessageId", "InboxConsumerId", "SequenceNumber"];
    private static readonly string[] _columnasIxOutboxIdSeq = ["OutboxId", "SequenceNumber"];
    private static readonly string[] _columnasIxPlazosPendientes = ["tipo_plazo", "cumplido", "fecha_limite"];
    private static readonly string[] _columnasUxPlazosClave = ["tipo_plazo", "referencia_id", "usuario_destinatario_id"];
    private static readonly string[] _columnasUxRegistrosClave = ["tipo_plazo", "referencia_id", "usuario_destinatario_id", "dias_anticipacion"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "configuraciones_recordatorio",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_plazo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                canal = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                excluir_si_cumplido = table.Column<bool>(type: "boolean", nullable: false),
                activo = table.Column<bool>(type: "boolean", nullable: false),
                dias_anticipacion = table.Column<int[]>(type: "integer[]", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_configuraciones_recordatorio", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "inbox_state",
            schema: "plataforma",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                ConsumerId = table.Column<Guid>(type: "uuid", nullable: false),
                LockId = table.Column<Guid>(type: "uuid", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true),
                Received = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ReceiveCount = table.Column<int>(type: "integer", nullable: false),
                ExpirationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Consumed = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Delivered = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_inbox_state", x => x.Id);
                table.UniqueConstraint("AK_inbox_state_MessageId_ConsumerId", x => new { x.MessageId, x.ConsumerId });
            });

        migrationBuilder.CreateTable(
            name: "notificaciones",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_hito = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                canal = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                prioridad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                estado_envio = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                intentos_envio = table.Column<int>(type: "integer", nullable: false),
                detalle_error_envio = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                mensaje = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                accion_esperada = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                url_accion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                entidad_tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                entidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                leida = table.Column<bool>(type: "boolean", nullable: false),
                fecha_envio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                fecha_lectura = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notificaciones", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "outbox_state",
            schema: "plataforma",
            columns: table => new
            {
                OutboxId = table.Column<Guid>(type: "uuid", nullable: false),
                LockId = table.Column<Guid>(type: "uuid", nullable: false),
                RowVersion = table.Column<byte[]>(type: "bytea", rowVersion: true, nullable: true),
                Created = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Delivered = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_state", x => x.OutboxId);
            });

        migrationBuilder.CreateTable(
            name: "plazos_vigilados",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_plazo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                programa_beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                convocatoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo_expediente = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                nombre_programa = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                fecha_limite = table.Column<DateOnly>(type: "date", nullable: false),
                cumplido = table.Column<bool>(type: "boolean", nullable: false),
                fecha_cumplimiento = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_plazos_vigilados", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "registros_recordatorio",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_plazo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                dias_anticipacion = table.Column<int>(type: "integer", nullable: false),
                notificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                correlacion_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_registros_recordatorio", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "outbox_message",
            schema: "plataforma",
            columns: table => new
            {
                SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                EnqueueTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                SentTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                Headers = table.Column<string>(type: "text", nullable: true),
                Properties = table.Column<string>(type: "text", nullable: true),
                InboxMessageId = table.Column<Guid>(type: "uuid", nullable: true),
                InboxConsumerId = table.Column<Guid>(type: "uuid", nullable: true),
                OutboxId = table.Column<Guid>(type: "uuid", nullable: true),
                MessageId = table.Column<Guid>(type: "uuid", nullable: false),
                ContentType = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                MessageType = table.Column<string>(type: "text", nullable: false),
                Body = table.Column<string>(type: "text", nullable: false),
                ConversationId = table.Column<Guid>(type: "uuid", nullable: true),
                CorrelationId = table.Column<Guid>(type: "uuid", nullable: true),
                InitiatorId = table.Column<Guid>(type: "uuid", nullable: true),
                RequestId = table.Column<Guid>(type: "uuid", nullable: true),
                SourceAddress = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                DestinationAddress = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ResponseAddress = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                FaultAddress = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ExpirationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_outbox_message", x => x.SequenceNumber);
                table.ForeignKey(
                    name: "FK_outbox_message_inbox_state_InboxMessageId_InboxConsumerId",
                    columns: x => new { x.InboxMessageId, x.InboxConsumerId },
                    principalSchema: "plataforma",
                    principalTable: "inbox_state",
                    principalColumns: _columnasFkInbox);
                table.ForeignKey(
                    name: "FK_outbox_message_outbox_state_OutboxId",
                    column: x => x.OutboxId,
                    principalSchema: "plataforma",
                    principalTable: "outbox_state",
                    principalColumn: "OutboxId");
            });

        migrationBuilder.CreateIndex(
            name: "ux_configuraciones_recordatorio_programa_tipo",
            schema: "plataforma",
            table: "configuraciones_recordatorio",
            columns: _columnasUxConfigRecordatorio,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_inbox_state_Delivered",
            schema: "plataforma",
            table: "inbox_state",
            column: "Delivered");

        migrationBuilder.CreateIndex(
            name: "ix_notificaciones_bandeja_usuario",
            schema: "plataforma",
            table: "notificaciones",
            columns: _columnasIxBandejaNotificaciones,
            descending: _ordenIxBandejaNotificaciones);

        migrationBuilder.CreateIndex(
            name: "IX_outbox_message_EnqueueTime",
            schema: "plataforma",
            table: "outbox_message",
            column: "EnqueueTime");

        migrationBuilder.CreateIndex(
            name: "IX_outbox_message_ExpirationTime",
            schema: "plataforma",
            table: "outbox_message",
            column: "ExpirationTime");

        migrationBuilder.CreateIndex(
            name: "IX_outbox_message_InboxMessageId_InboxConsumerId_SequenceNumber",
            schema: "plataforma",
            table: "outbox_message",
            columns: _columnasIxOutboxInboxSeq,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_outbox_message_OutboxId_SequenceNumber",
            schema: "plataforma",
            table: "outbox_message",
            columns: _columnasIxOutboxIdSeq,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_outbox_state_Created",
            schema: "plataforma",
            table: "outbox_state",
            column: "Created");

        migrationBuilder.CreateIndex(
            name: "ix_plazos_vigilados_pendientes",
            schema: "plataforma",
            table: "plazos_vigilados",
            columns: _columnasIxPlazosPendientes);

        migrationBuilder.CreateIndex(
            name: "ux_plazos_vigilados_clave",
            schema: "plataforma",
            table: "plazos_vigilados",
            columns: _columnasUxPlazosClave,
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_registros_recordatorio_clave",
            schema: "plataforma",
            table: "registros_recordatorio",
            columns: _columnasUxRegistrosClave,
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "configuraciones_recordatorio",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "notificaciones",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "outbox_message",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "plazos_vigilados",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "registros_recordatorio",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "inbox_state",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "outbox_state",
            schema: "plataforma");
    }
}
