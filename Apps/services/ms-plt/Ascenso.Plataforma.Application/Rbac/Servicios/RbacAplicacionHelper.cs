using System.Text.Json;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Entidades;
using Ascenso.Plataforma.Domain.Rbac.Eventos;

namespace Ascenso.Plataforma.Application.Rbac.Servicios;

/// <summary>
/// Helpers compartidos entre los casos de uso RBAC para resolución de permisos del catálogo
/// y publicación best-effort post-commit hacia auditoría y mensajería.
/// </summary>
internal static class RbacAplicacionHelper
{
    public const string AccionAuditoriaRolPermisos = "ROL_PERMISOS_ACTUALIZADO";
    public const string EntidadTipoRol = "Rol";

    public static string[] NormalizarCodigosPermisos(IReadOnlyCollection<string>? codigos)
    {
        if (codigos is null || codigos.Count == 0)
        {
            return [];
        }

        return codigos
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToArray();
    }

    public static async Task<IReadOnlyList<Permiso>> ResolverPermisosCatalogoAsync(
        IPermisoRepository permisoRepository,
        IReadOnlyCollection<string> codigosSolicitados,
        CancellationToken ct)
    {
        var codigosNormalizados = NormalizarCodigosPermisos(codigosSolicitados);

        if (codigosNormalizados.Length == 0)
        {
            throw new PermisosInvalidosException("El rol debe incluir al menos un permiso válido del catálogo.");
        }

        var permisosEncontrados = await permisoRepository.ObtenerPorCodigosAsync(codigosNormalizados, ct);
        var existentes = permisosEncontrados
            .Select(p => p.Codigo)
            .ToHashSet(StringComparer.Ordinal);

        var faltantes = codigosNormalizados
            .Where(codigo => !existentes.Contains(codigo))
            .ToArray();

        if (faltantes.Length > 0)
        {
            throw new PermisosInvalidosException(
                $"Los siguientes códigos de permiso no existen en el catálogo oficial: {string.Join(", ", faltantes)}.",
                faltantes);
        }

        return permisosEncontrados;
    }

    public static async Task PublicarEventosPostCommitAsync(
        RolPermisosActualizadoEvento evento,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventosPlataforma,
        IRegistradorFalloAuditoria registradorFallo,
        CancellationToken ct)
    {
        var detalleJson = JsonSerializer.Serialize(new
        {
            codigoRol = evento.CodigoRol,
            nombreRol = evento.NombreRol,
            tipoOperacion = evento.TipoOperacion,
            permisosAntes = evento.PermisosAntes,
            permisosDespues = evento.PermisosDespues,
            permisosAgregados = evento.PermisosAgregados,
            permisosRevocados = evento.PermisosRevocados,
            requiereRevocacionSesiones = evento.RequiereRevocacionSesiones
        });

        try
        {
            var eventoAuditoria = new EventoAuditoriaPlataforma(
                evento.EventId,
                AccionAuditoriaRolPermisos,
                EntidadTipoRol,
                evento.RolId,
                evento.ActorId,
                detalleJson,
                evento.FechaCambio,
                evento.CorrelationId,
                evento.VersionAgregado);

            await publicadorAuditoria.PublicarEventoAsync(eventoAuditoria, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallo.RegistrarErrorPublicacion(AccionAuditoriaRolPermisos, evento.RolId, ex);
        }

        try
        {
            await publicadorEventosPlataforma.PublicarRolPermisosActualizadoAsync(evento, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallo.RegistrarErrorPublicacion(
                nameof(RolPermisosActualizadoEvento),
                evento.RolId,
                ex);
        }
    }
}
