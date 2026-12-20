using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Identidad.Entidades;
using Ascenso.Plataforma.Domain.Identidad.Enums;

namespace Ascenso.Plataforma.Application.Identidad.DTOs;

internal static class UsuarioInternoMapeador
{
    public static string FormatearTipoUsuario(TipoUsuario tipo) => tipo switch
    {
        TipoUsuario.Interno => "INTERNO",
        TipoUsuario.EnlaceInstitucional => "ENLACE_INSTITUCIONAL",
        _ => tipo.ToString().ToUpperInvariant()
    };

    public static string FormatearEstadoUsuario(EstadoUsuario estado) => estado switch
    {
        EstadoUsuario.PendienteActivacion => "PENDIENTE_ACTIVACION",
        EstadoUsuario.Activo => "ACTIVO",
        EstadoUsuario.Inactivo => "INACTIVO",
        _ => estado.ToString().ToUpperInvariant()
    };

    public static string FormatearAlcanceRol(AlcanceRol alcance) => alcance switch
    {
        AlcanceRol.Global => "GLOBAL",
        AlcanceRol.Programa => "PROGRAMA",
        _ => alcance.ToString().ToUpperInvariant()
    };

    public static UsuarioInternoResumenDto MapearResumen(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        return new UsuarioInternoResumenDto(
            usuario.Id,
            usuario.Persona.Nombres,
            usuario.Persona.Apellidos,
            usuario.EmailLogin,
            FormatearTipoUsuario(usuario.TipoUsuario),
            FormatearEstadoUsuario(usuario.Estado),
            usuario.Requiere2FA,
            usuario.Version,
            usuario.ObtenerRolesCodigos(),
            usuario.ObtenerProgramasAsignados());
    }

    public static UsuarioInternoDto MapearDetalle(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        var asignaciones = usuario.Asignaciones
            .OrderBy(a => a.CodigoRol, StringComparer.Ordinal)
            .ThenBy(a => a.ProgramaBecaId)
            .Select(MapearAsignacion)
            .ToArray();

        return new UsuarioInternoDto(
            usuario.Id,
            usuario.PersonaId,
            usuario.Persona.Nombres,
            usuario.Persona.Apellidos,
            usuario.EmailLogin,
            usuario.Persona.TipoDocumento,
            usuario.Persona.NumeroDocumento,
            usuario.Persona.Telefono,
            FormatearTipoUsuario(usuario.TipoUsuario),
            FormatearEstadoUsuario(usuario.Estado),
            usuario.Requiere2FA,
            usuario.KeycloakSubjectId,
            usuario.UltimoAcceso,
            usuario.FechaDesactivacionUtc,
            usuario.MotivoDesactivacion,
            usuario.Version,
            usuario.FechaCreacion,
            usuario.FechaUltimaModificacion,
            asignaciones,
            usuario.ObtenerProgramasAsignados());
    }

    private static AsignacionRolDto MapearAsignacion(AsignacionRol asignacion)
        => new(
            asignacion.Id,
            asignacion.RolId,
            asignacion.CodigoRol,
            FormatearAlcanceRol(asignacion.Alcance),
            asignacion.ProgramaBecaId,
            asignacion.FechaAsignacionUtc);
}
