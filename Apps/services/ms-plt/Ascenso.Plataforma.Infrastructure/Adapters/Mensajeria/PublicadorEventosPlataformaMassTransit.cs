using Ascenso.Plataforma.Application.IntegracionEventos;
using Ascenso.Plataforma.Domain.Calendario.Eventos;
using Ascenso.Plataforma.Domain.Identidad.Eventos;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using Ascenso.Plataforma.Domain.Rbac.Eventos;
using Ascenso.Plataforma.Domain.SeguridadOtp.Eventos;
using Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Contratos;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Publica eventos de integración de MS-PLT hacia RabbitMQ mediante MassTransit.
/// </summary>
internal sealed partial class PublicadorEventosPlataformaMassTransit : IPublicadorEventosPlataforma
{
    private readonly IPublishEndpoint _publishEndpoint;
    private readonly ILogger<PublicadorEventosPlataformaMassTransit> _logger;

    public PublicadorEventosPlataformaMassTransit(
        IPublishEndpoint publishEndpoint,
        ILogger<PublicadorEventosPlataformaMassTransit> logger)
    {
        ArgumentNullException.ThrowIfNull(publishEndpoint);
        ArgumentNullException.ThrowIfNull(logger);

        _publishEndpoint = publishEndpoint;
        _logger = logger;
    }

    public async Task PublicarRolPermisosActualizadoAsync(
        RolPermisosActualizadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = RolPermisosActualizadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogEventoPublicado(_logger, nameof(RolPermisosActualizadoPayload), sobre.EventId, evento.CodigoRol);
    }

    public async Task PublicarUsuarioInternoCreadoAsync(
        UsuarioInternoCreadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoCreadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(_logger, nameof(UsuarioInternoCreadoPayload), sobre.EventId, evento.UsuarioId);
    }

    public async Task PublicarUsuarioInternoRolesActualizadosAsync(
        UsuarioInternoRolesActualizadosEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoRolesActualizadosPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(
            _logger,
            nameof(UsuarioInternoRolesActualizadosPayload),
            sobre.EventId,
            evento.UsuarioId);
    }

    public async Task PublicarUsuarioInternoDesactivadoAsync(
        UsuarioInternoDesactivadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoDesactivadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(_logger, nameof(UsuarioInternoDesactivadoPayload), sobre.EventId, evento.UsuarioId);
    }

    public async Task PublicarUsuarioInternoActivadoAsync(
        UsuarioInternoActivadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = UsuarioInternoActivadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogUsuarioEventoPublicado(_logger, nameof(UsuarioInternoActivadoPayload), sobre.EventId, evento.UsuarioId);
    }

    public async Task PublicarConsultaCreadaAsync(
        ConsultaCreadaEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = ConsultaCreadaPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogConsultaEventoPublicado(_logger, nameof(ConsultaCreadaPayload), sobre.EventId, evento.ConsultaId);
    }

    public async Task PublicarMensajeConsultaEnviadoAsync(
        MensajeConsultaEnviadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = MensajeConsultaEnviadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogConsultaEventoPublicado(_logger, nameof(MensajeConsultaEnviadoPayload), sobre.EventId, evento.ConsultaId);
    }

    public async Task PublicarConsultaCerradaAsync(
        ConsultaCerradaEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = ConsultaCerradaPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogConsultaEventoPublicado(_logger, nameof(ConsultaCerradaPayload), sobre.EventId, evento.ConsultaId);
    }

    public async Task PublicarPeriodoAcademicoCreadoAsync(
        PeriodoAcademicoCreadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = PeriodoAcademicoCreadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogPeriodoEventoPublicado(_logger, nameof(PeriodoAcademicoCreadoPayload), sobre.EventId, evento.PeriodoAcademicoId);
    }

    public async Task PublicarPeriodoAcademicoActualizadoAsync(
        PeriodoAcademicoActualizadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = PeriodoAcademicoActualizadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogPeriodoEventoPublicado(
            _logger,
            nameof(PeriodoAcademicoActualizadoPayload),
            sobre.EventId,
            evento.PeriodoAcademicoId);
    }

    public async Task PublicarPeriodoAcademicoActivadoAsync(
        PeriodoAcademicoActivadoEvento evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var sobre = PeriodoAcademicoActivadoPayload.CrearSobreIntegracion(evento);
        await _publishEndpoint.Publish(sobre, ct);

        LogPeriodoEventoPublicado(
            _logger,
            nameof(PeriodoAcademicoActivadoPayload),
            sobre.EventId,
            evento.PeriodoEntranteId);
    }

    public async Task PublicarEventoSeguridadOtpAsync(
        EventoSeguridadOtpRegistrado evento,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var mensaje = EventoSeguridadOtpMensaje.CrearDesdeDominio(evento);
        await _publishEndpoint.Publish(mensaje, ct);

        LogEventoSeguridadOtpPublicado(
            _logger,
            mensaje.EventId,
            evento.AutorizacionOtpId,
            evento.MotivoEvento);
    }

    [LoggerMessage(
        EventId = 3921,
        Level = LogLevel.Information,
        Message = "Evento de seguridad EventoSeguridadOTP ({EventId}) publicado para autorización {AutorizacionOtpId} con motivo {MotivoEvento}.")]
    private static partial void LogEventoSeguridadOtpPublicado(
        ILogger logger,
        Guid eventId,
        Guid autorizacionOtpId,
        string motivoEvento);

    [LoggerMessage(
        EventId = 3821,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para el periodo académico {PeriodoAcademicoId}.")]
    private static partial void LogPeriodoEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        Guid periodoAcademicoId);

    [LoggerMessage(
        EventId = 3721,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para {Referencia}.")]
    private static partial void LogEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        string referencia);

    [LoggerMessage(
        EventId = 3722,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para el usuario {UsuarioId}.")]
    private static partial void LogUsuarioEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        Guid usuarioId);

    [LoggerMessage(
        EventId = 3221,
        Level = LogLevel.Information,
        Message = "Evento de integración {EventType} ({EventId}) publicado para la consulta {ConsultaId}.")]
    private static partial void LogConsultaEventoPublicado(
        ILogger logger,
        string eventType,
        Guid eventId,
        Guid consultaId);
}
