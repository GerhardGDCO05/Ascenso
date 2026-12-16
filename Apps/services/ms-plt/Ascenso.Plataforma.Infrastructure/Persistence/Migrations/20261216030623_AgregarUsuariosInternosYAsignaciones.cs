using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AgregarUsuariosInternosYAsignaciones : Migration
{
    private static readonly string[] _columnasIndiceUsuarioRol = ["usuario_id", "rol_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "personas",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                nombres = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                apellidos = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                tipo_documento = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                numero_documento = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_personas", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "usuarios",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                persona_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo_usuario = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                email_login = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                email_normalizado = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                keycloak_subject_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                estado = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                requiere_2fa = table.Column<bool>(type: "boolean", nullable: false),
                ultimo_acceso = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                fecha_desactivacion_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                motivo_desactivacion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_usuarios", x => x.id);
                table.ForeignKey(
                    name: "FK_usuarios_personas_persona_id",
                    column: x => x.persona_id,
                    principalSchema: "plataforma",
                    principalTable: "personas",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "asignaciones_roles",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                rol_id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo_rol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                alcance = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                programa_beca_id = table.Column<Guid>(type: "uuid", nullable: true),
                fecha_asignacion_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_asignaciones_roles", x => x.id);
                table.ForeignKey(
                    name: "FK_asignaciones_roles_roles_rol_id",
                    column: x => x.rol_id,
                    principalSchema: "plataforma",
                    principalTable: "roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_asignaciones_roles_usuarios_usuario_id",
                    column: x => x.usuario_id,
                    principalSchema: "plataforma",
                    principalTable: "usuarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_asignaciones_roles_programa",
            schema: "plataforma",
            table: "asignaciones_roles",
            column: "programa_beca_id");

        migrationBuilder.CreateIndex(
            name: "IX_asignaciones_roles_rol_id",
            schema: "plataforma",
            table: "asignaciones_roles",
            column: "rol_id");

        migrationBuilder.CreateIndex(
            name: "ix_asignaciones_roles_usuario_rol",
            schema: "plataforma",
            table: "asignaciones_roles",
            columns: _columnasIndiceUsuarioRol);

        migrationBuilder.CreateIndex(
            name: "ux_usuarios_email_normalizado",
            schema: "plataforma",
            table: "usuarios",
            column: "email_normalizado",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_usuarios_keycloak_subject_id",
            schema: "plataforma",
            table: "usuarios",
            column: "keycloak_subject_id",
            unique: true,
            filter: "keycloak_subject_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ux_usuarios_persona_id",
            schema: "plataforma",
            table: "usuarios",
            column: "persona_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "asignaciones_roles",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "usuarios",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "personas",
            schema: "plataforma");
    }
}
