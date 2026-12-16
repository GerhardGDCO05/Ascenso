using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Plataforma.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class InicialRbacPlataforma : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "plataforma");

        migrationBuilder.CreateTable(
            name: "permisos",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                modulo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                es_sensible = table.Column<bool>(type: "boolean", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_permisos", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "roles",
            schema: "plataforma",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                nombre_normalizado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                es_sistema = table.Column<bool>(type: "boolean", nullable: false),
                exige_2fa = table.Column<bool>(type: "boolean", nullable: false),
                activo = table.Column<bool>(type: "boolean", nullable: false),
                fecha_creacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_creacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                fecha_ultima_modificacion = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                usuario_modificacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_roles", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "roles_permisos",
            schema: "plataforma",
            columns: table => new
            {
                rol_id = table.Column<Guid>(type: "uuid", nullable: false),
                permiso_id = table.Column<Guid>(type: "uuid", nullable: false),
                codigo_permiso = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                fecha_asignacion_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_roles_permisos", x => new { x.rol_id, x.permiso_id });
                table.ForeignKey(
                    name: "FK_roles_permisos_permisos_permiso_id",
                    column: x => x.permiso_id,
                    principalSchema: "plataforma",
                    principalTable: "permisos",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_roles_permisos_roles_rol_id",
                    column: x => x.rol_id,
                    principalSchema: "plataforma",
                    principalTable: "roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ux_permisos_codigo",
            schema: "plataforma",
            table: "permisos",
            column: "codigo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_roles_codigo",
            schema: "plataforma",
            table: "roles",
            column: "codigo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_roles_nombre_normalizado",
            schema: "plataforma",
            table: "roles",
            column: "nombre_normalizado",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_roles_permisos_permiso_id",
            schema: "plataforma",
            table: "roles_permisos",
            column: "permiso_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "roles_permisos",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "permisos",
            schema: "plataforma");

        migrationBuilder.DropTable(
            name: "roles",
            schema: "plataforma");
    }
}
