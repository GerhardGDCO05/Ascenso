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
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.CerrarConsulta;

public sealed class CerrarConsultaCommandHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly INotificadorTiempoRealConsulta _notificadorTiempoReal;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<CerrarConsultaCommand> _validator;
    private readonly OpcionesMensajeriaConsultas _opciones;
    private readonly OpcionesComunicaciones _opcionesComunicaciones;
    private readonly TimeProvider _timeProvider;

    public CerrarConsultaCommandHandler(
        IConsultaRepository consultaRepository,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        INotificadorTiempoRealConsulta notificadorTiempoReal,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<CerrarConsultaCommand> validator,
        OpcionesMensajeriaConsultas opciones,
        OpcionesComunicaciones opcionesComunicaciones,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(notificadorTiempoReal);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(opcionesComunicaciones);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _consultaRepository = consultaRepository;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _notificadorTiempoReal = notificadorTiempoReal;
        _publicadorEventos = publicadorEventos;
        _registradorFallos = registradorFallos;
        _validator = validator;
        _opciones = opciones;
        _opcionesComunicaciones = opcionesComunicaciones;
        _timeProvider = timeProvider;
    }

    public async Task<ConsultaDetalleEquipoDto> EjecutarAsync(
        CerrarConsultaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        Consulta? consultaPersistida = null;
        ConsultaCerradaEvento? eventoCerrada = null;
        EstadoConsulta estadoAnterior = default;

        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            var consulta = await _consultaRepository.ObtenerPorIdConMensajesAsync(
                command.ConsultaId,
                _opciones.LimiteMaximoMensajes,
                token)
                ?? throw new ConsultaNoEncontradaException(command.ConsultaId);

            // Prioridad de seguridad: verificar PBAC y alcance antes de revelar estado o conflicto de versión (403 sobre 409).
            ValidadorAlcanceEquipoConsultas.ValidarAccesoConsulta(_usuarioActual, consulta);

            if (command.VersionEsperada.HasValue && consulta.Version != command.VersionEsperada.Value)
            {
                throw new ExcepcionConflictoConcurrencia(
                    $"La consulta '{consulta.Id}' fue modificada por otro operador (versión actual: {consulta.Version}, esperada: {command.VersionEsperada.Value}).");
            }

            estadoAnterior = consulta.Estado;
            var ahoraUtc = _timeProvider.GetUtcNow();

            consulta.Cerrar(usuarioId, ahoraUtc, command.NotaInterna);
            consultaPersistida = consulta;

            eventoCerrada = consulta.EventosDominio
                .OfType<ConsultaCerradaEvento>()
                .Last();

            await _unitOfWork.GuardarCambiosAsync(token);
        }, ct);

        try
        {
            await _notificadorTiempoReal.NotificarConsultaCerradaAsync(
                consultaPersistida!.Id,
                estadoAnterior,
                consultaPersistida.Version,
                eventoCerrada!.FechaCierreUtc,
                ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFallos.RegistrarErrorPublicacion("CONSULTA_CERRADA_TIEMPO_REAL", consultaPersistida!.Id, ex);
        }

        try
        {
            await _publicadorEventos.PublicarConsultaCerradaAsync(eventoCerrada!, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFallos.RegistrarErrorPublicacion("CONSULTA_CERRADA", consultaPersistida!.Id, ex);
        }

        var nombres = await _consultaRepository.ObtenerNombresSolicitantesAsync(
            [consultaPersistida!.UsuarioSolicitanteId],
            ct);

        nombres.TryGetValue(consultaPersistida.UsuarioSolicitanteId, out var nombreSolicitante);

        return ConsultaMapeador.MapearDetalleEquipo(
            consultaPersistida,
            nombreSolicitante,
            _opcionesComunicaciones.UrlBaseFrontend);
    }
}
