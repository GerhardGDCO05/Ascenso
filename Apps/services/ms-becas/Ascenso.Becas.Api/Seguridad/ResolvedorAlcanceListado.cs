using System.Security.Claims;
using Ascenso.Becas.Application.Excepciones;

namespace Ascenso.Becas.Api.Seguridad;

/// <summary>
/// Alcance de autorización resuelto para los listados paginados de becas y ofertas.
/// </summary>
internal sealed record AlcanceListadoResuelto(
    Guid? PostulanteEstudianteId,
    IReadOnlyCollection<Guid>? ProgramasPermitidos);

/// <summary>
/// Resuelve de forma fail-closed el alcance de lectura de un listado según el rol y los claims.
/// </summary>
internal static class ResolvedorAlcanceListado
{
    public static AlcanceListadoResuelto Resolver(
        ClaimsPrincipal usuario,
        AutorizacionOptions opciones,
        Guid? programaSolicitado)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(opciones);

        var roles = LectorClaims.Valores(usuario, opciones.ClaimRol);
        bool TieneRol(string codigoRol)
            => roles.Contains(codigoRol, StringComparer.OrdinalIgnoreCase)
                || usuario.IsInRole(codigoRol);

        if (TieneRol(opciones.RolDireccion))
        {
            return new AlcanceListadoResuelto(null, null);
        }

        if (TieneRol(PoliticasSeguridad.RolCoordinadorPrograma))
        {
            var programas = LectorClaims.Valores(usuario, opciones.ClaimProgramaIds)
                .Select(valor => Guid.TryParse(valor, out var id) && id != Guid.Empty ? (Guid?)id : null)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToArray();

            if (programas.Length == 0)
            {
                throw new OperacionNoPermitidaException(
                    "El coordinador no tiene programas asignados para consultar este listado.");
            }

            if (programaSolicitado.HasValue
                && programaSolicitado.Value != Guid.Empty
                && !programas.Contains(programaSolicitado.Value))
            {
                throw new OperacionNoPermitidaException(
                    "El programa solicitado está fuera del alcance asignado al coordinador.");
            }

            return new AlcanceListadoResuelto(null, programas);
        }

        if (TieneRol(PoliticasSeguridad.RolPostulante) || TieneRol(PoliticasSeguridad.RolBecario))
        {
            var valorPostulante = LectorClaims.PrimerValor(usuario, opciones.ClaimPostulanteId);
            if (!Guid.TryParse(valorPostulante, out var postulanteId) || postulanteId == Guid.Empty)
            {
                throw new OperacionNoPermitidaException(
                    "No se pudo verificar el identificador del titular de la sesión.");
            }

            return new AlcanceListadoResuelto(postulanteId, null);
        }

        throw new OperacionNoPermitidaException(
            "El usuario no tiene permisos para consultar este listado.");
    }

    /// <summary>
    /// Resuelve el alcance fail-closed para lecturas financieras de desembolsos y datos de pago.
    /// </summary>
    public static AlcanceListadoResuelto ResolverFinanciero(
        ClaimsPrincipal usuario,
        AutorizacionOptions opciones,
        Guid? programaSolicitado)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(opciones);

        var roles = LectorClaims.Valores(usuario, opciones.ClaimRol);
        bool TieneRol(string codigoRol)
            => roles.Contains(codigoRol, StringComparer.OrdinalIgnoreCase)
                || usuario.IsInRole(codigoRol);

        if (TieneRol(opciones.RolDireccion) || TieneRol(PoliticasSeguridad.RolAdministradorFinanciero))
        {
            return new AlcanceListadoResuelto(null, null);
        }

        if (TieneRol(PoliticasSeguridad.RolCoordinadorPrograma))
        {
            return ResolverAlcanceCoordinador(usuario, opciones, programaSolicitado);
        }

        throw new OperacionNoPermitidaException(
            "El usuario no tiene permisos para consultar información financiera de desembolsos.");
    }

    /// <summary>
    /// Resuelve el alcance fail-closed para listados de renovaciones, pausas y reportes académicos.
    /// </summary>
    public static AlcanceListadoResuelto ResolverBecarioOEquipo(
        ClaimsPrincipal usuario,
        AutorizacionOptions opciones,
        Guid? programaSolicitado)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(opciones);

        var roles = LectorClaims.Valores(usuario, opciones.ClaimRol);
        bool TieneRol(string codigoRol)
            => roles.Contains(codigoRol, StringComparer.OrdinalIgnoreCase)
                || usuario.IsInRole(codigoRol);

        if (TieneRol(opciones.RolDireccion))
        {
            return new AlcanceListadoResuelto(null, null);
        }

        if (TieneRol(PoliticasSeguridad.RolCoordinadorPrograma))
        {
            return ResolverAlcanceCoordinador(usuario, opciones, programaSolicitado);
        }

        if (TieneRol(PoliticasSeguridad.RolBecario))
        {
            var valorPostulante = LectorClaims.PrimerValor(usuario, opciones.ClaimPostulanteId);
            if (!Guid.TryParse(valorPostulante, out var postulanteId) || postulanteId == Guid.Empty)
            {
                throw new OperacionNoPermitidaException(
                    "No se pudo verificar el identificador del titular de la sesión.");
            }

            return new AlcanceListadoResuelto(postulanteId, null);
        }

        throw new OperacionNoPermitidaException(
            "El usuario no tiene permisos para consultar este listado.");
    }

    private static AlcanceListadoResuelto ResolverAlcanceCoordinador(
        ClaimsPrincipal usuario,
        AutorizacionOptions opciones,
        Guid? programaSolicitado)
    {
        var programas = LectorClaims.Valores(usuario, opciones.ClaimProgramaIds)
            .Select(valor => Guid.TryParse(valor, out var id) && id != Guid.Empty ? (Guid?)id : null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        if (programas.Length == 0)
        {
            throw new OperacionNoPermitidaException(
                "El coordinador no tiene programas asignados para consultar este listado.");
        }

        if (programaSolicitado.HasValue
            && programaSolicitado.Value != Guid.Empty
            && !programas.Contains(programaSolicitado.Value))
        {
            throw new OperacionNoPermitidaException(
                "El programa solicitado está fuera del alcance asignado al coordinador.");
        }

        return new AlcanceListadoResuelto(null, programas);
    }
}
