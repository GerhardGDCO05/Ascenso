using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Comunicaciones.Opciones;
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

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.ResponderConsultaEquipo;

public sealed class ResponderConsultaEquipoCommandHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly INotificadorTiempoRealConsulta _notificadorTiempoReal;
    private readonly IRegistroPresenciaConsultas _registroPresencia;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IDespachadorAvisoRespuestaOffline _despachadorAvisoOffline;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<ResponderConsultaEquipoCommand> _validator;
    private readonly OpcionesMensajeriaConsultas _opciones;
    private readonly OpcionesComunicaciones _opcionesComunicaciones;
    private readonly TimeProvider _timeProvider;

    public ResponderConsultaEquipoCommandHandler(
        IConsultaRepository consultaRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        INotificadorTiempoRealConsulta notificadorTiempoReal,
        IRegistroPresenciaConsultas registroPresencia,
        IPublicadorEventosPlataforma publicadorEventos,
        IDespachadorAvisoRespuestaOffline despachadorAvisoOffline,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<ResponderConsultaEquipoCommand> validator,
        OpcionesMensajeriaConsultas opciones,
        OpcionesComunicaciones opcionesComunicaciones,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(notificadorTiempoReal);
        ArgumentNullException.ThrowIfNull(registroPresencia);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(despachadorAvisoOffline);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(opcionesComunicaciones);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _consultaRepository = consultaRepository;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _notificadorTiempoReal = notificadorTiempoReal;
        _registroPresencia = registroPresencia;
        _publicadorEventos = publicadorEventos;
        _despachadorAvisoOffline = despachadorAvisoOffline;
        _registradorFallos = registradorFallos;
        _validator = validator;
        _opciones = opciones;
        _opcionesComunicaciones = opcionesComunicaciones;
        _timeProvider = timeProvider;
    }

    public async Task<MensajeConsultaDto> EjecutarAsync(
        ResponderConsultaEquipoCommand command,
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
        Guid usuarioSolicitanteId = Guid.Empty;
        TipoReferenciaConsulta tipoReferencia = default;
        Guid referenciaId = Guid.Empty;
        MensajeConsultaEnviadoEvento? eventoBase = null;

        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            var consulta = await _consultaRepository.ObtenerPorIdAsync(command.ConsultaId, token)
                ?? throw new ConsultaNoEncontradaException(command.ConsultaId);

            // Prioridad de seguridad: verificar PBAC y alcance antes de revelar estado o conflicto de versión (403 sobre 409).
            ValidadorAlcanceEquipoConsultas.ValidarAccesoConsulta(_usuarioActual, consulta);

            if (command.VersionEsperada.HasValue && consulta.Version != command.VersionEsperada.Value)
            {
                throw new ExcepcionConflictoConcurrencia(
                    $"La consulta '{consulta.Id}' fue modificada por otro operador (versión actual: {consulta.Version}, esperada: {command.VersionEsperada.Value}).");
            }

            estadoAnterior = consulta.Estado;
            usuarioSolicitanteId = consulta.UsuarioSolicitanteId;
            tipoReferencia = consulta.TipoReferencia;
            referenciaId = consulta.ReferenciaId;

            var rolEquipo = ValidadorAlcanceEquipoConsultas.ResolverRolOperador(_usuarioActual);
            var ahoraUtc = _timeProvider.GetUtcNow();

            mensajePersistido = consulta.RegistrarRespuestaEquipo(
                usuarioId,
                rolEquipo,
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

        try
        {
            await _publicadorEventos.PublicarMensajeConsultaEnviadoAsync(eventoBase!, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFallos.RegistrarErrorPublicacion("MENSAJE_CONSULTA_ENVIADO", command.ConsultaId, ex);
        }

        var solicitanteConectado = _registroPresencia.HaySolicitanteConectadoEnConsulta(
            command.ConsultaId,
            usuarioSolicitanteId);

        if (!solicitanteConectado)
        {
            var urlConsulta = ConsultaMapeador.ConstruirUrlConsulta(
                _opcionesComunicaciones.UrlBaseFrontend,
                command.ConsultaId);

            var solicitudOffline = new SolicitudAvisoRespuestaOffline(
                command.ConsultaId,
                usuarioSolicitanteId,
                tipoReferencia,
                referenciaId,
                urlConsulta,
                fechaActualizacionUtc);

            try
            {
                await _despachadorAvisoOffline.DespacharAsync(solicitudOffline, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _registradorFallos.RegistrarErrorPublicacion("AVISO_RESPUESTA_OFFLINE", command.ConsultaId, ex);
            }
        }

        return dto;
    }
}
