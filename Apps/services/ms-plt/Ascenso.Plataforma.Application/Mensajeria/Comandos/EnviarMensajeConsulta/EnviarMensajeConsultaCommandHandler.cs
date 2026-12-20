using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Entidades;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.EnviarMensajeConsulta;

public sealed class EnviarMensajeConsultaCommandHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly INotificadorTiempoRealConsulta _notificadorTiempoReal;
    private readonly IRegistroPresenciaConsultas _registroPresencia;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<EnviarMensajeConsultaCommand> _validator;
    private readonly OpcionesMensajeriaConsultas _opciones;
    private readonly TimeProvider _timeProvider;

    public EnviarMensajeConsultaCommandHandler(
        IConsultaRepository consultaRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        INotificadorTiempoRealConsulta notificadorTiempoReal,
        IRegistroPresenciaConsultas registroPresencia,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<EnviarMensajeConsultaCommand> validator,
        OpcionesMensajeriaConsultas opciones,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(notificadorTiempoReal);
        ArgumentNullException.ThrowIfNull(registroPresencia);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _consultaRepository = consultaRepository;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _notificadorTiempoReal = notificadorTiempoReal;
        _registroPresencia = registroPresencia;
        _publicadorEventos = publicadorEventos;
        _registradorFallos = registradorFallos;
        _validator = validator;
        _opciones = opciones;
        _timeProvider = timeProvider;
    }

    public async Task<MensajeConsultaDto> EjecutarAsync(
        EnviarMensajeConsultaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        MensajeConsulta? mensajePersistido = null;
        EstadoConsulta estadoAnterior = default;
        EstadoConsulta estadoActual = default;
        int versionConsulta = 0;
        DateTimeOffset fechaActualizacionUtc = default;
        MensajeConsultaEnviadoEvento? eventoBase = null;

        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            var consulta = await _consultaRepository.ObtenerPorIdAsync(command.ConsultaId, token)
                ?? throw new ConsultaNoEncontradaException(command.ConsultaId);

            estadoAnterior = consulta.Estado;
            var rolRemitente = ConsultaMapeador.ResolverRolSolicitante(consulta.TipoReferencia);
            var ahoraUtc = _timeProvider.GetUtcNow();

            mensajePersistido = consulta.AgregarMensajeSolicitante(
                usuarioId,
                rolRemitente,
                command.Contenido,
                _opciones.LongitudMaximaMensaje,
                ahoraUtc);

            estadoActual = consulta.Estado;
            versionConsulta = consulta.Version;
            fechaActualizacionUtc = mensajePersistido.FechaEnvio;

            eventoBase = consulta.EventosDominio
                .OfType<MensajeConsultaEnviadoEvento>()
                .Last(e => e.MensajeId == mensajePersistido.Id);

            await _consultaRepository.AgregarMensajeAsync(mensajePersistido, token);
            await _unitOfWork.GuardarCambiosAsync(token);
        }, ct);

        var dto = ConsultaMapeador.MapearMensaje(mensajePersistido!);

        try
        {
            await _notificadorTiempoReal.NotificarMensajeRecibidoAsync(
                command.ConsultaId,
                dto,
                estadoAnterior,
                estadoActual,
                versionConsulta,
                fechaActualizacionUtc,
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFallos.RegistrarErrorPublicacion("MENSAJE_CONSULTA_TIEMPO_REAL", command.ConsultaId, ex);
        }

        var equipoConectado = _registroPresencia.HayEquipoConectadoEnConsulta(command.ConsultaId);
        var eventoPublicacion = new MensajeConsultaEnviadoEvento(
            eventoBase!.ConsultaId,
            eventoBase.MensajeId,
            eventoBase.UsuarioRemitenteId,
            eventoBase.RolRemitente,
            eventoBase.TipoReferencia,
            eventoBase.ReferenciaId,
            eventoBase.ProgramaId,
            eventoBase.EstadoAnterior,
            eventoBase.EstadoActual,
            equipoConectado,
            eventoBase.VersionConsulta,
            eventoBase.OccurredAt,
            eventoBase.EventId);

        try
        {
            await _publicadorEventos.PublicarMensajeConsultaEnviadoAsync(eventoPublicacion, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFallos.RegistrarErrorPublicacion("MENSAJE_CONSULTA_ENVIADO", command.ConsultaId, ex);
        }

        return dto;
    }
}
