using Ascenso.Plataforma.Domain.Excepciones;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Plataforma.Infrastructure.Persistence;

/// <summary>
/// Traduce violaciones de restricciones únicas de PostgreSQL a excepciones de dominio.
/// </summary>
internal static class TraductorExcepcionesPersistencia
{
    public static Exception? TraducirSiAplica(DbUpdateException excepcion)
    {
        ArgumentNullException.ThrowIfNull(excepcion);

        if (excepcion.InnerException is not PostgresException pg
            || !string.Equals(pg.SqlState, PostgresErrorCodes.UniqueViolation, StringComparison.Ordinal))
        {
            return null;
        }

        if (string.Equals(pg.ConstraintName, "ux_roles_codigo", StringComparison.OrdinalIgnoreCase)
            || string.Equals(pg.ConstraintName, "ux_roles_nombre_normalizado", StringComparison.OrdinalIgnoreCase))
        {
            return new RolDuplicadoException("Ya existe un rol registrado con el mismo código o nombre.");
        }

        if (string.Equals(pg.ConstraintName, "ux_usuarios_email_normalizado", StringComparison.OrdinalIgnoreCase)
            || string.Equals(pg.ConstraintName, "ux_usuarios_keycloak_subject_id", StringComparison.OrdinalIgnoreCase))
        {
            return new UsuarioDuplicadoException(
                "Ya existe un usuario registrado con el mismo correo electrónico o sujeto de identidad.");
        }

        return new ExcepcionConflictoConcurrencia(
            "Ya existe un registro con los mismos datos únicos.",
            ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
    }
}
