using System.Text.Json;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Identidad.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Identidad.Agregados;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Rbac.Agregados;

namespace Ascenso.Plataforma.Application.Identidad.Servicios;

/// <summary>
/// Helpers compartidos entre casos de uso de usuarios internos para resolver roles,
/// validar existencia real de programas y publicar eventos de auditoría e integración post-commit.
/// </summary>
internal static class IdentidadAplicacionHelper
{
    public const string EntidadTipoUsuario = "Usuario";
    public const string AccionAuditoriaCreado = "USUARIO_INTERNO_CREADO";
    public const string AccionAuditoriaRolesActualizados = "USUARIO_INTERNO_ROLES_ACTUALIZADOS";
    public const string AccionAuditoriaDesactivado = "USUARIO_INTERNO_DESACTIVADO";
    public const string AccionAuditoriaActivado = "USUARIO_INTERNO_ACTIVADO";

    public static async Task<List<SolicitudAsignacionRol>> ResolverYValidarAsignacionesAsync(
        IRolRepository rolRepository,
        IValidadorProgramasClient validadorProgramas,
        IReadOnlyCollection<AsignacionRolSolicitudDto> solicitudes,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rolRepository);
        ArgumentNullException.ThrowIfNull(validadorProgramas);
        ArgumentNullException.ThrowIfNull(solicitudes);

        var rolesPorCodigo = new Dictionary<string, Rol>(StringComparer.Ordinal);
        var todosProgramas = new HashSet<Guid>();
        var resultado = new List<SolicitudAsignacionRol>(solicitudes.Count);

        foreach (var item in solicitudes)
        {
            var codigoNormalizado = Rol.NormalizarCodigo(item.CodigoRol);

            if (!rolesPorCodigo.TryGetValue(codigoNormalizado, out var rol))
            {
                rol = await rolRepository.ObtenerPorCodigoAsync(codigoNormalizado, ct)
                    ?? throw new ExcepcionReglaNegocio(
                        "ROL_NO_EXISTENTE",
                        $"El rol '{codigoNormalizado}' no existe en el catálogo oficial.",
                        400);

                rolesPorCodigo[codigoNormalizado] = rol;
            }

            var programaIds = (item.ProgramaIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToArray();

            foreach (var programaId in programaIds)
            {
                todosProgramas.Add(programaId);
            }

            resultado.Add(new SolicitudAsignacionRol(rol, programaIds));
        }

        if (todosProgramas.Count > 0)
        {
            await validadorProgramas.ValidarExistenciaProgramasAsync(todosProgramas, ct);
        }

        return resultado;
    }

    public static async Task PublicarAuditoriaBestEffortAsync(
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFallo,
        Guid eventId,
        Guid correlationId,
        int versionAgregado,
        string accion,
        Guid usuarioId,
        Guid actorId,
        object detalle,
        DateTimeOffset fechaUtc,
        CancellationToken ct,
        string? motivo = null)
    {
        try
        {
            var eventoAuditoria = new EventoAuditoriaPlataforma(
                eventId,
                accion,
                EntidadTipoUsuario,
                usuarioId,
                actorId,
                JsonSerializer.Serialize(detalle),
                fechaUtc.ToUniversalTime(),
                correlationId,
                versionAgregado,
                motivo);

            await publicadorAuditoria.PublicarEventoAsync(eventoAuditoria, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallo.RegistrarErrorPublicacion(accion, usuarioId, ex);
        }
    }

    public static async Task PublicarIntegracionBestEffortAsync(
        Func<CancellationToken, Task> publicacion,
        IRegistradorFalloAuditoria registradorFallo,
        string accion,
        Guid usuarioId,
        CancellationToken ct)
    {
        try
        {
            await publicacion(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallo.RegistrarErrorPublicacion(accion, usuarioId, ex);
        }
    }
}
