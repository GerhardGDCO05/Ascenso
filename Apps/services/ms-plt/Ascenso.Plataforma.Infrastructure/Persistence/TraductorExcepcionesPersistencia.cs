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

        return new ExcepcionConflictoConcurrencia(
            "Ya existe un registro con los mismos datos únicos.",
            ExcepcionConflictoConcurrencia.CodigoRestriccionUnicidad);
    }
}
