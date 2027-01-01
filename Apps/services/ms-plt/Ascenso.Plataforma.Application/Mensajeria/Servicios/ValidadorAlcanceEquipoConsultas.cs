using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Rbac.Servicios;

namespace Ascenso.Plataforma.Application.Mensajeria.Servicios;

/// <summary>
/// Aplica la autorización PBAC oficial (<c>mensajeria:atender_postulaciones</c> y <c>mensajeria:atender_becas</c>)
/// y el alcance por <c>programa_ids</c> para las operaciones del equipo de la Fundación (RF-32 / RF-37).
/// </summary>
public static class ValidadorAlcanceEquipoConsultas
{
    public const string RolEquipoPorDefecto = "EQUIPO_FUNDACION";
    private const string RolMarcaSegundoFactor = "EXIGE_2FA";

    private static readonly HashSet<string> _rolesNoAdministrativos = new(StringComparer.Ordinal)
    {
        CatalogoRbacSistema.RolPostulante,
        CatalogoRbacSistema.RolBecario,
        CatalogoRbacSistema.RolEnlaceUniversidad
    };

    public static bool EsOperadorAdministrativo(IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);

        var rolesNormalizados = roles
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToUpperInvariant())
            .Where(r => !string.Equals(r, RolMarcaSegundoFactor, StringComparison.Ordinal))
            .ToArray();

        return rolesNormalizados.Length > 0
            && rolesNormalizados.Any(rol => !_rolesNoAdministrativos.Contains(rol));
    }

    public static void ValidarRolEquipo(IUsuarioActual usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (!EsOperadorAdministrativo(usuario.Roles))
        {
            throw new AccesoConsultaDenegadoException(
                "Solo personal administrativo autorizado puede acceder a la bandeja de consultas del equipo.");
        }
    }

    public static IReadOnlyList<TipoReferenciaConsulta> ObtenerTiposPermitidos(IUsuarioActual usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ValidarRolEquipo(usuario);

        var permisos = usuario.Permisos
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);

        var tipos = new List<TipoReferenciaConsulta>(2);

        if (permisos.Contains(CatalogoRbacSistema.PermisoMensajeriaAtenderPostulaciones))
        {
            tipos.Add(TipoReferenciaConsulta.Postulacion);
        }

        if (permisos.Contains(CatalogoRbacSistema.PermisoMensajeriaAtenderBecas))
        {
            tipos.Add(TipoReferenciaConsulta.Beca);
        }

        if (tipos.Count == 0)
        {
            throw new AccesoConsultaDenegadoException(
                "No cuentas con permisos para atender consultas de la Fundación.");
        }

        return tipos;
    }

    /// <summary>
    /// Retorna <c>null</c> únicamente cuando el operador posee rol <c>DIRECCION</c> sin restricción de programas
    /// (alcance global), una colección con los programas autorizados cuando su alcance está acotado por
    /// <c>programa_ids</c>, o una colección vacía (fail-closed) para cualquier otro rol administrativo sin programas.
    /// </summary>
    public static IReadOnlyCollection<Guid>? ObtenerProgramasRestringidos(IUsuarioActual usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ValidarRolEquipo(usuario);

        var programasValidos = usuario.ProgramaIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (programasValidos.Length > 0)
        {
            return programasValidos;
        }

        var roles = NormalizarRoles(usuario);
        return roles.Contains(CatalogoRbacSistema.RolDireccion)
            ? null
            : [];
    }

    public static void ValidarAccesoConsulta(IUsuarioActual usuario, Consulta consulta)
    {
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(consulta);

        var tiposPermitidos = ObtenerTiposPermitidos(usuario);
        if (!tiposPermitidos.Contains(consulta.TipoReferencia))
        {
            throw new AccesoConsultaDenegadoException(
                "No tienes permiso para atender consultas de este tipo de expediente.");
        }

        var programasRestringidos = ObtenerProgramasRestringidos(usuario);
        if (programasRestringidos is not null && !programasRestringidos.Contains(consulta.ProgramaId))
        {
            throw new AccesoConsultaDenegadoException(
                "No tienes alcance sobre el programa asociado a esta consulta.");
        }
    }

    public static string ResolverRolOperador(IUsuarioActual usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        var roles = NormalizarRoles(usuario);

        if (roles.Contains(CatalogoRbacSistema.RolDireccion))
        {
            return CatalogoRbacSistema.RolDireccion;
        }

        if (roles.Contains(CatalogoRbacSistema.RolCoordinadorPrograma))
        {
            return CatalogoRbacSistema.RolCoordinadorPrograma;
        }

        if (roles.Contains(CatalogoRbacSistema.RolAdminFinanciero))
        {
            return CatalogoRbacSistema.RolAdminFinanciero;
        }

        var primerRol = usuario.Roles
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToUpperInvariant())
            .FirstOrDefault();

        if (string.IsNullOrWhiteSpace(primerRol))
        {
            return RolEquipoPorDefecto;
        }

        return primerRol.Length > Consulta.LongitudMaximaRolRemitente
            ? primerRol[..Consulta.LongitudMaximaRolRemitente]
            : primerRol;
    }

    private static HashSet<string> NormalizarRoles(IUsuarioActual usuario)
        => usuario.Roles
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToUpperInvariant())
            .ToHashSet(StringComparer.Ordinal);
}
