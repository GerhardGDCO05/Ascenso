using System.Security.Claims;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Microsoft.AspNetCore.Authorization;

namespace Ascenso.Plataforma.Api.Seguridad;

/// <summary>
/// Políticas y constantes PBAC (permisos atómicos <c>recurso:accion</c> en claim <c>permissions</c>)
/// alineadas con <c>docs/est_ndar_de_permisos_y_realm.md</c>.
/// </summary>
public static class PoliticasPermisosPlataforma
{
    public const string ClaimPermissions = "permissions";

    public const string GestionRoles = "PoliticaGestionRoles";
    public const string LecturaRoles = "PoliticaLecturaRoles";
    public const string DirectorioComite = "PoliticaDirectorioComite";
    public const string AsignacionRoles = "PoliticaAsignacionRoles";
    public const string AtencionPostulaciones = "PoliticaAtencionPostulaciones";
    public const string AtencionMensajeria = "PoliticaAtencionMensajeria";
    public const string GestionCalendario = "PoliticaGestionCalendario";
    public const string ActivacionPeriodoCalendario = "PoliticaActivacionPeriodoCalendario";
    public const string ServicioInterno = "PoliticaServicioInterno";

    public const string PermisoRolesGestionar = "roles:gestionar";
    public const string PermisoUsuariosAsignarRoles = "usuarios:asignar_roles";
    public const string PermisoMensajeriaAtenderPostulaciones = "mensajeria:atender_postulaciones";
    public const string PermisoMensajeriaAtenderBecas = "mensajeria:atender_becas";
    public const string PermisoCalendarioGestionar = "calendario:gestionar";
    public const string PermisoCalendarioActivarPeriodo = "calendario:activar_periodo";

    public static AuthorizationPolicyBuilder RequerirPermiso(
        this AuthorizationPolicyBuilder builder,
        string permisoRequerido)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(permisoRequerido);

        return builder
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => TienePermiso(contexto.User, permisoRequerido));
    }

    public static AuthorizationPolicyBuilder RequerirAlgunoDePermisos(
        this AuthorizationPolicyBuilder builder,
        params string[] permisosRequeridos)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(permisosRequeridos);

        if (permisosRequeridos.Length == 0)
        {
            throw new ArgumentException("Debe especificarse al menos un permiso requerido.", nameof(permisosRequeridos));
        }

        return builder
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => permisosRequeridos.Any(p => TienePermiso(contexto.User, p)));
    }

    public static bool TienePermiso(ClaimsPrincipal usuario, string permisoRequerido)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentException.ThrowIfNullOrWhiteSpace(permisoRequerido);

        var esperado = permisoRequerido.Trim().ToLowerInvariant();

        return usuario.FindAll(ClaimPermissions)
            .SelectMany(c => VerificadorSegundoFactorJwt.ExtraerValores(c.Value))
            .Any(valor => string.Equals(valor, esperado, StringComparison.Ordinal));
    }

    public static bool TieneRolAdministrativo(ClaimsPrincipal usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        var roles = usuario.FindAll("roles")
            .Concat(usuario.FindAll(ClaimTypes.Role))
            .SelectMany(claim => VerificadorSegundoFactorJwt.ExtraerValores(claim.Value));

        return ValidadorAlcanceEquipoConsultas.EsOperadorAdministrativo(roles);
    }

    public static bool EsClienteInternoPermitido(
        ClaimsPrincipal usuario,
        IReadOnlyCollection<string>? clientesPermitidos)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (clientesPermitidos is null || clientesPermitidos.Count == 0)
        {
            return false;
        }

        var permitidosNormalizados = clientesPermitidos
            .Where(valor => !string.IsNullOrWhiteSpace(valor))
            .Select(valor => valor.Trim())
            .ToArray();

        if (permitidosNormalizados.Length == 0)
        {
            return false;
        }

        var clienteId = usuario.FindFirst("client_id")?.Value
            ?? usuario.FindFirst("azp")?.Value;

        if (string.IsNullOrWhiteSpace(clienteId))
        {
            return false;
        }

        var clienteLimpio = clienteId.Trim();
        return permitidosNormalizados.Any(permitido =>
            string.Equals(permitido, clienteLimpio, StringComparison.OrdinalIgnoreCase));
    }
}
