using Ascenso.Postulaciones.Application.Auditoria.Eventos;
using Ascenso.Postulaciones.Application.Auditoria.Interfaces;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria.Contratos;
using MassTransit;
using Microsoft.Extensions.Logging;
using AuditoriaContratos = Ascenso.Contratos.Auditoria;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Publicador MassTransit/RabbitMQ de decisiones auditables hacia <c>MS-AUD</c>
/// (<c>Ascenso.Auditoria:DecisionAuditable</c>, <c>RF-35</c> / <c>RF-39</c> / <c>DEC-08</c>).
/// Aplica semántica <em>fire-and-forget</em> post-commit con registro de advertencia ante fallos del broker.
/// </summary>
public sealed partial class PublicadorAuditoriaMassTransit : IPublicadorAuditoria
{
    private const string AccionAprobacion = "APROBACION";
    private const string AccionRechazo = "RECHAZO";
    private const string AccionActivacion = "ACTIVACION";
    private const string AccionSuspension = "SUSPENSION";
    private const string AccionReanudacion = "REANUDACION";
    private const string AccionRevocacion = "REVOCACION";

    private const string EntidadConflictoInteres = "ConflictoInteres";
    private const string EntidadPostulacion = "Postulacion";
    private const string RolSistema = "SISTEMA";
    private const string RolCoordinador = "COORDINADOR_PROGRAMA";
    private const string RolPostulante = "POSTULANTE";
    private const string NombreSistema = "Sistema MS-POS";
    private const int LongitudMaximaMotivo = 2000;

    private readonly IPublishEndpoint _publishEndpoint;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PublicadorAuditoriaMassTransit> _logger;

    public PublicadorAuditoriaMassTransit(
        IPublishEndpoint publishEndpoint,
        TimeProvider timeProvider,
        ILogger<PublicadorAuditoriaMassTransit> logger)
    {
        _publishEndpoint = publishEndpoint ?? throw new ArgumentNullException(nameof(publishEndpoint));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task PublicarConflictoInteresRegistradoAsync(
        EventoConflictoInteresRegistrado evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var fechaUtc = ResolverFechaUtc(evento.FechaUtc);
        var usuarioAutorId = ResolverUsuarioAutor(evento.UsuarioActorId);
        var rolAutor = usuarioAutorId == UsuarioSistema.Id
            ? RolSistema
            : NormalizarTexto(evento.RolDeclarante, RolCoordinador);
        var accionOrigen = NormalizarTexto(evento.Accion, EventoConflictoInteresRegistrado.NombreAccion);
        var estadoNuevo = NormalizarTexto(evento.EstadoSeguimiento, EventoConflictoInteresRegistrado.NombreAccion);
        var motivo = NormalizarMotivo(
            $"[{accionOrigen}] postulacionId={evento.PostulacionId:D}; convocatoriaId={evento.ConvocatoriaId:D}; {evento.MotivoJustificado}");

        var sobre = CrearSobre(
            fechaUtc,
            aggregateId: evento.ConflictoInteresId,
            payload: new AuditoriaContratos.DecisionAuditable
            {
                TipoAccion = AccionSuspension,
                FechaHoraDecision = fechaUtc,
                UsuarioAutorId = usuarioAutorId,
                RolAutor = rolAutor,
                NombreAutor = ResolverNombreAutor(usuarioAutorId, rolAutor),
                EntidadAfectada = EntidadConflictoInteres,
                IdEntidadAfectada = evento.ConflictoInteresId,
                EstadoAnterior = null,
                EstadoNuevo = estadoNuevo,
                MotivoJustificado = motivo,
                PostulanteEstudianteId = null,
                BecaId = null,
                ProgramaBecaId = null,
                OperacionCriticaConOtp = false
            });

        await PublicarConResilienciaAsync(sobre, accionOrigen, cancellationToken);
    }

    public async Task PublicarDelegadoConflictoAsignadoAsync(
        EventoDelegadoConflictoAsignado evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var fechaUtc = ResolverFechaUtc(evento.FechaUtc);
        var usuarioAutorId = ResolverUsuarioAutor(evento.UsuarioActorId);
        var rolAutor = usuarioAutorId == UsuarioSistema.Id
            ? RolSistema
            : NormalizarTexto(evento.RolDeclarante, RolCoordinador);
        var accionOrigen = NormalizarTexto(evento.Accion, EventoDelegadoConflictoAsignado.NombreAccion);
        var estadoNuevo = NormalizarTexto(evento.EstadoSeguimiento, EventoDelegadoConflictoAsignado.NombreAccion);
        var tipoDelegado = NormalizarTexto(evento.TipoDelegado, "DELEGADO");
        var motivo = NormalizarMotivo(
            $"[{accionOrigen}] postulacionId={evento.PostulacionId:D}; delegadoId={evento.UsuarioDelegadoId:D}; tipoDelegado={tipoDelegado}; {evento.MotivoJustificado}");

        var sobre = CrearSobre(
            fechaUtc,
            aggregateId: evento.ConflictoInteresId,
            payload: new AuditoriaContratos.DecisionAuditable
            {
                TipoAccion = AccionAprobacion,
                FechaHoraDecision = fechaUtc,
                UsuarioAutorId = usuarioAutorId,
                RolAutor = rolAutor,
                NombreAutor = ResolverNombreAutor(usuarioAutorId, rolAutor),
                EntidadAfectada = EntidadConflictoInteres,
                IdEntidadAfectada = evento.ConflictoInteresId,
                EstadoAnterior = EstadoSeguimientoConflictoInteres.DelegacionPendiente.ACodigo(),
                EstadoNuevo = estadoNuevo,
                MotivoJustificado = motivo,
                PostulanteEstudianteId = null,
                BecaId = null,
                ProgramaBecaId = null,
                OperacionCriticaConOtp = false
            });

        await PublicarConResilienciaAsync(sobre, accionOrigen, cancellationToken);
    }

    public async Task PublicarPostulacionRecibidaAsync(
        EventoAuditoriaPostulacionRecibida evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var fechaUtc = ResolverFechaUtc(evento.FechaEnvioUtc);
        var usuarioAutorId = ResolverUsuarioAutor(evento.UsuarioActorId);
        var rolAutor = usuarioAutorId == UsuarioSistema.Id ? RolSistema : RolPostulante;
        var accionOrigen = NormalizarTexto(evento.Accion, EventoAuditoriaPostulacionRecibida.NombreAccion);
        var motivo = NormalizarMotivo(
            $"[{accionOrigen}] Postulación {evento.CodigoPostulacion} recibida con {evento.CantidadDocumentosCongelados} documento(s) congelado(s).");

        var sobre = CrearSobre(
            fechaUtc,
            aggregateId: evento.PostulacionId,
            payload: new AuditoriaContratos.DecisionAuditable
            {
                TipoAccion = AccionActivacion,
                FechaHoraDecision = fechaUtc,
                UsuarioAutorId = usuarioAutorId,
                RolAutor = rolAutor,
                NombreAutor = ResolverNombreAutor(usuarioAutorId, rolAutor),
                EntidadAfectada = EntidadPostulacion,
                IdEntidadAfectada = evento.PostulacionId,
                EstadoAnterior = "BORRADOR",
                EstadoNuevo = "RECIBIDA",
                MotivoJustificado = motivo,
                PostulanteEstudianteId = evento.PostulanteId == Guid.Empty ? null : evento.PostulanteId,
                BecaId = null,
                ProgramaBecaId = null,
                OperacionCriticaConOtp = false
            });

        await PublicarConResilienciaAsync(sobre, accionOrigen, cancellationToken);
    }

    public async Task PublicarRevisionDocumentalAsync(
        EventoAuditoriaRevisionDocumental evento,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var fechaUtc = ResolverFechaUtc(evento.FechaUtc);
        var usuarioAutorId = ResolverUsuarioAutor(evento.UsuarioActorId);
        var accionOrigen = NormalizarTexto(evento.Accion, "REVISION_DOCUMENTAL");
        var estadoNuevo = NormalizarTexto(evento.EstadoPostulacionResultante, "EN_VERIFICACION");
        var rolAutor = ResolverRolRevisionDocumental(usuarioAutorId, accionOrigen);
        var detalle = string.IsNullOrWhiteSpace(evento.Detalle)
            ? $"[{accionOrigen}] Postulación {evento.CodigoPostulacion} en estado {estadoNuevo}."
            : $"[{accionOrigen}] {evento.Detalle.Trim()}";
        var motivo = NormalizarMotivo(detalle);

        var sobre = CrearSobre(
            fechaUtc,
            aggregateId: evento.PostulacionId,
            payload: new AuditoriaContratos.DecisionAuditable
            {
                TipoAccion = MapearTipoAccionRevisionDocumental(accionOrigen, estadoNuevo),
                FechaHoraDecision = fechaUtc,
                UsuarioAutorId = usuarioAutorId,
                RolAutor = rolAutor,
                NombreAutor = ResolverNombreAutor(usuarioAutorId, rolAutor),
                EntidadAfectada = EntidadPostulacion,
                IdEntidadAfectada = evento.PostulacionId,
                EstadoAnterior = null,
                EstadoNuevo = estadoNuevo,
                MotivoJustificado = motivo,
                PostulanteEstudianteId = null,
                BecaId = null,
                ProgramaBecaId = null,
                OperacionCriticaConOtp = false
            });

        await PublicarConResilienciaAsync(sobre, accionOrigen, cancellationToken);
    }

    private static AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable> CrearSobre(
        DateTimeOffset fechaUtc,
        Guid aggregateId,
        AuditoriaContratos.DecisionAuditable payload)
        => new()
        {
            EventId = UuidV7.Nuevo(fechaUtc),
            OccurredAt = fechaUtc,
            CorrelationId = UuidV7.Nuevo(fechaUtc),
            Producer = RutasMensajeriaAuditoria.NombreProductor,
            AggregateId = aggregateId,
            AggregateVersion = 1,
            Payload = payload
        };

    private async Task PublicarConResilienciaAsync(
        AuditoriaContratos.EventoIntegracion<AuditoriaContratos.DecisionAuditable> sobre,
        string accionOrigen,
        CancellationToken cancellationToken)
    {
        try
        {
            await _publishEndpoint.Publish(
                sobre,
                ctx =>
                {
                    ctx.MessageId = sobre.EventId;
                    ctx.CorrelationId = sobre.CorrelationId;
                },
                cancellationToken);

            LogDecisionAuditablePublicada(
                _logger,
                accionOrigen,
                sobre.Payload.TipoAccion,
                sobre.EventId,
                sobre.CorrelationId,
                sobre.AggregateId);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            LogAdvertenciaPublicacionAuditoria(
                _logger,
                accionOrigen,
                sobre.EventId,
                sobre.CorrelationId,
                sobre.AggregateId,
                excepcion);
        }
    }

    private DateTimeOffset ResolverFechaUtc(DateTimeOffset fechaEvento)
        => fechaEvento != default
            ? fechaEvento.ToUniversalTime()
            : _timeProvider.GetUtcNow().ToUniversalTime();

    private static Guid ResolverUsuarioAutor(Guid usuarioActorId)
        => usuarioActorId == Guid.Empty ? UsuarioSistema.Id : usuarioActorId;

    private static string ResolverNombreAutor(Guid usuarioAutorId, string rolAutor)
        => usuarioAutorId == UsuarioSistema.Id
            ? NombreSistema
            : $"{rolAutor} ({usuarioAutorId:D})";

    private static string ResolverRolRevisionDocumental(Guid usuarioAutorId, string accion)
    {
        if (usuarioAutorId == UsuarioSistema.Id)
        {
            return RolSistema;
        }

        return accion is EventoAuditoriaRevisionDocumental.AccionDocumentoSubsanado
            or EventoAuditoriaRevisionDocumental.AccionPostulacionRetirada
            ? RolPostulante
            : RolCoordinador;
    }

    private static string MapearTipoAccionRevisionDocumental(string accion, string estadoResultante)
        => accion switch
        {
            EventoAuditoriaRevisionDocumental.AccionDocumentoRechazado => AccionRechazo,
            EventoAuditoriaRevisionDocumental.AccionSubsanacionVencida => AccionRechazo,
            EventoAuditoriaRevisionDocumental.AccionDocumentoSubsanado => AccionReanudacion,
            EventoAuditoriaRevisionDocumental.AccionSubsanacionReabierta => AccionReanudacion,
            EventoAuditoriaRevisionDocumental.AccionPostulacionRetirada => AccionRevocacion,
            EventoAuditoriaRevisionDocumental.AccionElegibilidadDictaminada
                when string.Equals(estadoResultante, "NO_ELEGIBLE", StringComparison.OrdinalIgnoreCase) => AccionRechazo,
            _ => AccionAprobacion
        };

    private static string NormalizarTexto(string? valor, string respaldo)
        => string.IsNullOrWhiteSpace(valor) ? respaldo : valor.Trim();

    private static string NormalizarMotivo(string texto)
    {
        var limpio = texto.Trim();
        return limpio.Length <= LongitudMaximaMotivo
            ? limpio
            : limpio[..LongitudMaximaMotivo];
    }

    [LoggerMessage(
        EventId = 4401,
        Level = LogLevel.Information,
        Message = "Decisión auditable {AccionOrigen} (tipoAccion={TipoAccion}, eventId={EventId}, correlationId={CorrelationId}) publicada para agregado {AggregateId}.")]
    private static partial void LogDecisionAuditablePublicada(
        ILogger logger,
        string accionOrigen,
        string tipoAccion,
        Guid eventId,
        Guid correlationId,
        Guid aggregateId);

    [LoggerMessage(
        EventId = 4402,
        Level = LogLevel.Warning,
        Message = "No se pudo publicar la decisión auditable {AccionOrigen} (eventId={EventId}, correlationId={CorrelationId}) para agregado {AggregateId}. La transacción principal se mantiene confirmada (DEC-08).")]
    private static partial void LogAdvertenciaPublicacionAuditoria(
        ILogger logger,
        string accionOrigen,
        Guid eventId,
        Guid correlationId,
        Guid aggregateId,
        Exception exception);
}
