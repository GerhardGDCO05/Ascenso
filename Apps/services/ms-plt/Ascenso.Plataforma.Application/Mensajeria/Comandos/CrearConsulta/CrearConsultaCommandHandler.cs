using Ascenso.Plataforma.Application.Auditoria.Interfaces;
using Ascenso.Plataforma.Application.Common;
using Ascenso.Plataforma.Application.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.DTOs;
using Ascenso.Plataforma.Application.Mensajeria.Interfaces;
using Ascenso.Plataforma.Application.Mensajeria.Opciones;
using Ascenso.Plataforma.Application.Mensajeria.Servicios;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Agregados;
using Ascenso.Plataforma.Domain.Mensajeria.Eventos;
using FluentValidation;

namespace Ascenso.Plataforma.Application.Mensajeria.Comandos.CrearConsulta;

public sealed class CrearConsultaCommandHandler
{
    private readonly IConsultaRepository _consultaRepository;
    private readonly IVerificadorTitularidadReferenciaClient _verificadorTitularidad;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IUsuarioActual _usuarioActual;
    private readonly IPublicadorEventosPlataforma _publicadorEventos;
    private readonly IRegistroPresenciaConsultas _registroPresencia;
    private readonly IRegistradorFalloAuditoria _registradorFallos;
    private readonly IValidator<CrearConsultaCommand> _validator;
    private readonly OpcionesMensajeriaConsultas _opciones;
    private readonly TimeProvider _timeProvider;

    public CrearConsultaCommandHandler(
        IConsultaRepository consultaRepository,
        IVerificadorTitularidadReferenciaClient verificadorTitularidad,
        IUnitOfWork unitOfWork,
        IUsuarioActual usuarioActual,
        IPublicadorEventosPlataforma publicadorEventos,
        IRegistroPresenciaConsultas registroPresencia,
        IRegistradorFalloAuditoria registradorFallos,
        IValidator<CrearConsultaCommand> validator,
        OpcionesMensajeriaConsultas opciones,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(consultaRepository);
        ArgumentNullException.ThrowIfNull(verificadorTitularidad);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarioActual);
        ArgumentNullException.ThrowIfNull(publicadorEventos);
        ArgumentNullException.ThrowIfNull(registroPresencia);
        ArgumentNullException.ThrowIfNull(registradorFallos);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _consultaRepository = consultaRepository;
        _verificadorTitularidad = verificadorTitularidad;
        _unitOfWork = unitOfWork;
        _usuarioActual = usuarioActual;
        _publicadorEventos = publicadorEventos;
        _registroPresencia = registroPresencia;
        _registradorFallos = registradorFallos;
        _validator = validator;
        _opciones = opciones;
        _timeProvider = timeProvider;
    }

    public async Task<ConsultaDetalleDto> EjecutarAsync(
        CrearConsultaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var usuarioId = _usuarioActual.ObtenerUsuarioIdRequerido();
        await _validator.ValidateAndThrowAsync(command, ct);

        if (!ConsultaMapeador.TryParsearTipoReferencia(command.TipoReferencia, out var tipoReferencia))
        {
            throw new MensajeConsultaInvalidoException("El tipo de referencia debe ser POSTULACION o BECA.");
        }

        var verificacion = await _verificadorTitularidad.VerificarTitularidadAsync(
            tipoReferencia,
            command.ReferenciaId,
            usuarioId,
            _usuarioActual.PostulanteId,
            ct);

        if (!verificacion.Existe)
        {
            throw new ReferenciaConsultaNoEncontradaException(
                ConsultaMapeador.FormatearTipoReferencia(tipoReferencia),
                command.ReferenciaId);
        }

        if (!verificacion.EsTitular)
        {
            throw new AccesoConsultaDenegadoException(
                "No puede crear una consulta sobre una postulación o beca que no le pertenece.");
        }

        var programaIdEfectivo = verificacion.ProgramaId != Guid.Empty
            ? verificacion.ProgramaId
            : command.ProgramaId;

        var rolRemitente = ConsultaMapeador.ResolverRolSolicitante(tipoReferencia);
        var ahoraUtc = _timeProvider.GetUtcNow();

        var consulta = Consulta.Crear(
            usuarioId,
            rolRemitente,
            tipoReferencia,
            command.ReferenciaId,
            programaIdEfectivo,
            command.Asunto,
            command.MensajeInicial,
            _opciones.LongitudMaximaMensaje,
            ahoraUtc);

        await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
        {
            await _consultaRepository.AgregarAsync(consulta, token);
            await _unitOfWork.GuardarCambiosAsync(token);
        }, ct);

        var eventoBase = consulta.EventosDominio.OfType<ConsultaCreadaEvento>().Single();
        var equipoConectado = _registroPresencia.HayEquipoConectadoEnConsulta(consulta.Id);
        var eventoPublicacion = new ConsultaCreadaEvento(
            eventoBase.ConsultaId,
            eventoBase.UsuarioSolicitanteId,
            eventoBase.TipoReferencia,
            eventoBase.ReferenciaId,
            eventoBase.ProgramaId,
            eventoBase.MensajeInicialId,
            equipoConectado,
            eventoBase.VersionConsulta,
            eventoBase.OccurredAt,
            eventoBase.EventId);

        try
        {
            await _publicadorEventos.PublicarConsultaCreadaAsync(eventoPublicacion, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _registradorFallos.RegistrarErrorPublicacion("CONSULTA_CREADA", consulta.Id, ex);
        }

        return ConsultaMapeador.MapearDetalle(consulta);
    }
}
