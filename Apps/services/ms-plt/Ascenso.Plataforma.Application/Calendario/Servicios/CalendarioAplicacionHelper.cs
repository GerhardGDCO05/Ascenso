using System.Text.Json;
using Ascenso.Plataforma.Application.Auditoria.Eventos;
using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Calendario.Enums;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Calendario.Servicios;

internal static class CalendarioAplicacionHelper
{
    public const string EntidadTipoPeriodo = "PERIODO_ACADEMICO";
    public const string AccionCreado = "PERIODO_ACADEMICO_CREADO";
    public const string AccionActualizado = "PERIODO_ACADEMICO_ACTUALIZADO";
    public const string AccionActivado = "PERIODO_ACADEMICO_ACTIVADO";
    public const string AccionEliminado = "PERIODO_ACADEMICO_ELIMINADO";

    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    public static async Task PublicarCreadoPostCommitAsync(
        PeriodoAcademicoCreadoEvento evento,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        CancellationToken ct)
    {
        var detalle = JsonSerializer.Serialize(new
        {
            evento.Codigo,
            evento.Nombre,
            evento.OrdenSecuencia,
            evento.FechaInicio,
            evento.FechaFin,
            Estado = evento.Estado.ACodigo(),
            evento.EsActual
        }, _opcionesJson);

        try
        {
            await publicadorAuditoria.PublicarEventoAsync(
                new EventoAuditoriaPlataforma(
                    evento.EventId,
                    AccionCreado,
                    EntidadTipoPeriodo,
                    evento.PeriodoAcademicoId,
                    evento.UsuarioActorId,
                    detalle,
                    evento.FechaUtc,
                    evento.CorrelationId),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion(AccionCreado, evento.PeriodoAcademicoId, ex);
        }

        try
        {
            await publicadorEventos.PublicarPeriodoAcademicoCreadoAsync(evento, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion("BUS_" + AccionCreado, evento.PeriodoAcademicoId, ex);
        }
    }

    public static async Task PublicarActualizadoPostCommitAsync(
        PeriodoAcademicoActualizadoEvento evento,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        CancellationToken ct)
    {
        var detalle = JsonSerializer.Serialize(new
        {
            Antes = SnapshotPeriodoPayload.DesdeDominio(evento.EstadoAntes),
            Despues = SnapshotPeriodoPayload.DesdeDominio(evento.EstadoDespues),
            evento.Motivo,
            evento.Version
        }, _opcionesJson);

        try
        {
            await publicadorAuditoria.PublicarEventoAsync(
                new EventoAuditoriaPlataforma(
                    evento.EventId,
                    AccionActualizado,
                    EntidadTipoPeriodo,
                    evento.PeriodoAcademicoId,
                    evento.UsuarioActorId,
                    detalle,
                    evento.FechaUtc,
                    evento.CorrelationId,
                    evento.Version,
                    evento.Motivo),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion(AccionActualizado, evento.PeriodoAcademicoId, ex);
        }

        try
        {
            await publicadorEventos.PublicarPeriodoAcademicoActualizadoAsync(evento, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion("BUS_" + AccionActualizado, evento.PeriodoAcademicoId, ex);
        }
    }

    public static async Task PublicarActivadoPostCommitAsync(
        PeriodoAcademicoActivadoEvento evento,
        IPublicadorAuditoria publicadorAuditoria,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        CancellationToken ct)
    {
        var detalle = JsonSerializer.Serialize(new
        {
            evento.PeriodoEntranteId,
            evento.CodigoEntrante,
            evento.NombreEntrante,
            evento.OrdenSecuenciaEntrante,
            evento.PeriodoSalienteId,
            evento.CodigoSaliente,
            evento.VersionEntrante
        }, _opcionesJson);

        try
        {
            await publicadorAuditoria.PublicarEventoAsync(
                new EventoAuditoriaPlataforma(
                    evento.EventId,
                    AccionActivado,
                    EntidadTipoPeriodo,
                    evento.PeriodoEntranteId,
                    evento.UsuarioActorId,
                    detalle,
                    evento.FechaUtc,
                    evento.CorrelationId,
                    evento.VersionEntrante),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion(AccionActivado, evento.PeriodoEntranteId, ex);
        }

        try
        {
            await publicadorEventos.PublicarPeriodoAcademicoActivadoAsync(evento, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion("BUS_" + AccionActivado, evento.PeriodoEntranteId, ex);
        }
    }

    public static async Task PublicarEliminadoPostCommitAsync(
        Guid periodoAcademicoId,
        string codigo,
        Guid actorId,
        DateTimeOffset fechaUtc,
        IPublicadorAuditoria publicadorAuditoria,
        IRegistradorFalloAuditoria registradorFallos,
        CancellationToken ct)
    {
        var detalle = JsonSerializer.Serialize(new { Codigo = codigo }, _opcionesJson);

        try
        {
            await publicadorAuditoria.PublicarEventoAsync(
                new EventoAuditoriaPlataforma(
                    UuidV7.Nuevo(fechaUtc),
                    AccionEliminado,
                    EntidadTipoPeriodo,
                    periodoAcademicoId,
                    actorId,
                    detalle,
                    fechaUtc),
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            registradorFallos.RegistrarErrorPublicacion(AccionEliminado, periodoAcademicoId, ex);
        }
    }
}
