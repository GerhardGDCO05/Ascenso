using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarHitosPostulante;

/// <summary>
/// Procesa, de forma asíncrona e idempotente por <c>EventId</c>, los hitos del ciclo de vida del postulante
/// y del becario publicados por <c>MS-POS</c> y <c>MS-BEC</c>:
/// <list type="bullet">
/// <item>RF-29 (HU-29A): crea la notificación en la bandeja y envía el correo con qué ocurrió y qué se espera.</item>
/// <item>RF-30 (HU-30A): registra, reprograma o cierra los plazos vigilados del postulante o becario
/// (subsanación documental, aceptación de oferta, reporte académico y solicitud de renovación).</item>
/// </list>
/// Un fallo del correo nunca revierte la notificación ni bloquea a los servicios productores.
/// </summary>
public sealed partial class ProcesarHitosPostulanteCommandHandler
{
    public const string EventoPostulacionRecibida = "PostulacionRecibida";
    public const string EventoDocumentoRechazado = "DocumentoPostulacionRechazado";
    public const string EventoDocumentoSubsanado = "DocumentoPostulacionSubsanado";
    public const string EventoSubsanacionReabierta = "SubsanacionDocumentalReabierta";
    public const string EventoResultadoElegibilidad = "ResultadoElegibilidadPostulacion";
    public const string EventoHechoHistorialBecario = "HechoHistorialBecario";
    public const string EventoOfertaBecaEmitida = "OfertaBecaEmitida";
    public const string EventoDesembolso = "ResultadoDesembolso";
    public const string EventoRenovacionSolicitada = "RenovacionBecaSolicitada";

    public const string EntidadHistorialBeca = "BECA";
    public const string EntidadHistorialOferta = "OFERTA_BECA";
    public const string EntidadHistorialCompromiso = "COMPROMISO_BECARIO";

    public const string EstadoBecaActiva = "ACTIVA";
    public const string EstadoBecaSuspendida = "SUSPENDIDA";
    public const string EstadoBecaRenovada = "RENOVADA";
    public const string EstadoBecaRevocada = "REVOCADA";
    public const string EstadoBecaConcluida = "CONCLUIDA";
    public const string EstadoOfertaPendiente = "PENDIENTE_RESPUESTA";
    public const string EstadoCompromisoRechazado = "RECHAZADO";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly IExpedienteDestinatarioRepository _expedienteRepository;
    private readonly IPlazoVigiladoRepository _plazoVigiladoRepository;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorUsuarioPostulante _resolvedorUsuario;
    private readonly IDirectorioPostulantesClient _directorioPostulantes;
    private readonly ICalendarioProgramaClient _calendarioPrograma;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly TimeProvider _timeProvider;

    public ProcesarHitosPostulanteCommandHandler(
        IEventoIntegracionProcesadoRepository eventosProcesadosRepository,
        IExpedienteDestinatarioRepository expedienteRepository,
        IPlazoVigiladoRepository plazoVigiladoRepository,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IResolvedorUsuarioPostulante resolvedorUsuario,
        IDirectorioPostulantesClient directorioPostulantes,
        ICalendarioProgramaClient calendarioPrograma,
        IServicioCorreoElectronico servicioCorreo,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(eventosProcesadosRepository);
        ArgumentNullException.ThrowIfNull(expedienteRepository);
        ArgumentNullException.ThrowIfNull(plazoVigiladoRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(resolvedorUsuario);
        ArgumentNullException.ThrowIfNull(directorioPostulantes);
        ArgumentNullException.ThrowIfNull(calendarioPrograma);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _eventosProcesadosRepository = eventosProcesadosRepository;
        _expedienteRepository = expedienteRepository;
        _plazoVigiladoRepository = plazoVigiladoRepository;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _resolvedorUsuario = resolvedorUsuario;
        _directorioPostulantes = directorioPostulantes;
        _calendarioPrograma = calendarioPrograma;
        _servicioCorreo = servicioCorreo;
        _timeProvider = timeProvider;
    }

    // ---------------------------------------------------------------- MS-POS

    public Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        NotificarPostulacionRecibidaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.PostulacionId, command.PostulanteId);

        return ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoPostulacionRecibida,
            becaId: null,
            command.PostulanteId,
            ConstructorMensajePostulante.PostulacionRecibida(command.PostulacionId, command.CodigoPostulacion),
            async (contexto, token) =>
            {
                await ProyectarAsync(
                    TipoExpedienteDestinatario.Postulacion,
                    command.PostulacionId,
                    command.PostulanteId,
                    command.ProgramaBecaId,
                    command.PeriodoAcademicoId,
                    command.CodigoPostulacion,
                    contexto.AhoraUtc,
                    token);
            },
            ct);
    }

    public Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        NotificarDocumentoRechazadoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.PostulacionId, command.PostulanteId, command.DocumentoPostulacionId);

        var fechaLimite = ConstructorMensajePostulante.AFechaCaracas(command.FechaLimiteCorreccion);

        return ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoDocumentoRechazado,
            becaId: null,
            command.PostulanteId,
            ConstructorMensajePostulante.DocumentoRechazado(
                command.PostulacionId,
                command.DocumentoPostulacionId,
                command.CodigoPostulacion,
                command.MotivoRechazo,
                fechaLimite),
            async (contexto, token) =>
            {
                var expediente = await ProyectarAsync(
                    TipoExpedienteDestinatario.Postulacion,
                    command.PostulacionId,
                    command.PostulanteId,
                    programaBecaId: null,
                    periodoAcademicoId: null,
                    command.CodigoPostulacion,
                    contexto.AhoraUtc,
                    token);

                await RegistrarPlazoAsync(
                    contexto,
                    TipoPlazoVencimiento.SubsanacionDocumental,
                    command.DocumentoPostulacionId,
                    expediente.ProgramaBecaId,
                    becaId: null,
                    expediente.PeriodoAcademicoId,
                    command.CodigoPostulacion,
                    fechaLimite,
                    reprogramarSiExiste: true,
                    token);
            },
            ct);
    }

    public Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        RegistrarDocumentoSubsanadoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.PostulacionId, command.DocumentoPostulacionId);

        return ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoDocumentoSubsanado,
            becaId: null,
            postulanteId: null,
            mensaje: null,
            async (contexto, token) =>
            {
                var pendientes = await _plazoVigiladoRepository.ListarPendientesPorReferenciaAsync(
                    TipoPlazoVencimiento.SubsanacionDocumental,
                    command.DocumentoPostulacionId,
                    token);
                CerrarPlazos(contexto, pendientes);
            },
            ct);
    }

    public Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        NotificarSubsanacionReabiertaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.PostulacionId, command.PostulanteId);

        var documentos = (command.DocumentosReabiertosIds ?? [])
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        var fechaLimite = ConstructorMensajePostulante.AFechaCaracas(command.NuevaFechaLimiteCorreccion);

        return ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoSubsanacionReabierta,
            becaId: null,
            command.PostulanteId,
            ConstructorMensajePostulante.SubsanacionReabierta(
                command.PostulacionId,
                command.CodigoPostulacion,
                Math.Max(documentos.Length, 1),
                fechaLimite),
            async (contexto, token) =>
            {
                var expediente = await ProyectarAsync(
                    TipoExpedienteDestinatario.Postulacion,
                    command.PostulacionId,
                    command.PostulanteId,
                    programaBecaId: null,
                    periodoAcademicoId: null,
                    command.CodigoPostulacion,
                    contexto.AhoraUtc,
                    token);

                foreach (var documentoId in documentos)
                {
                    await RegistrarPlazoAsync(
                        contexto,
                        TipoPlazoVencimiento.SubsanacionDocumental,
                        documentoId,
                        expediente.ProgramaBecaId,
                        becaId: null,
                        expediente.PeriodoAcademicoId,
                        command.CodigoPostulacion,
                        fechaLimite,
                        reprogramarSiExiste: true,
                        token);
                }
            },
            ct);
    }

    public Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        NotificarResultadoElegibilidadCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.PostulacionId, command.PostulanteId);

        return ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoResultadoElegibilidad,
            becaId: null,
            command.PostulanteId,
            ConstructorMensajePostulante.ResultadoElegibilidad(
                command.PostulacionId,
                command.CodigoPostulacion,
                command.Elegible,
                command.ResumenSinPii),
            async (contexto, token) =>
            {
                await ProyectarAsync(
                    TipoExpedienteDestinatario.Postulacion,
                    command.PostulacionId,
                    command.PostulanteId,
                    programaBecaId: null,
                    periodoAcademicoId: null,
                    command.CodigoPostulacion,
                    contexto.AhoraUtc,
                    token);
            },
            ct);
    }

    // ---------------------------------------------------------------- MS-BEC

    public async Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        ProcesarHechoHistorialBecarioCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.BecaId, command.PostulanteId);

        var tipoEntidad = Normalizar(command.TipoEntidad);
        var estadoNuevo = Normalizar(command.EstadoNuevo);
        var estadoAnterior = Normalizar(command.EstadoAnterior);
        var esBeca = tipoEntidad == EntidadHistorialBeca;
        var activacion = esBeca && estadoNuevo == EstadoBecaActiva;

        var mensaje = (tipoEntidad, estadoNuevo) switch
        {
            (EntidadHistorialBeca, EstadoBecaActiva) => estadoAnterior == EstadoBecaSuspendida
                ? ConstructorMensajePostulante.BecaReactivada(command.BecaId)
                : ConstructorMensajePostulante.BecaActivada(command.BecaId),
            (EntidadHistorialBeca, EstadoBecaSuspendida) => ConstructorMensajePostulante.BecaSuspendida(command.BecaId),
            (EntidadHistorialBeca, EstadoBecaRenovada) => ConstructorMensajePostulante.BecaRenovada(command.BecaId),
            (EntidadHistorialBeca, EstadoBecaRevocada) => ConstructorMensajePostulante.BecaFinalizada(command.BecaId, revocada: true),
            (EntidadHistorialBeca, EstadoBecaConcluida) => ConstructorMensajePostulante.BecaFinalizada(command.BecaId, revocada: false),
            (EntidadHistorialCompromiso, EstadoCompromisoRechazado) when command.EntidadReferenciaId != Guid.Empty =>
                ConstructorMensajePostulante.CompromisoRechazado(command.EntidadReferenciaId),
            _ => null
        };

        // RF-30: fechas del calendario del programa (MS-PRG), consultadas fuera de la transacción.
        DateOnly? fechaReporte = null;
        DateOnly? finVentanaRenovacion = null;
        if (activacion && command.ProgramaBecaId != Guid.Empty && command.PeriodoAcademicoId != Guid.Empty)
        {
            fechaReporte = await _calendarioPrograma.ObtenerFechaLimiteReporteAcademicoAsync(
                command.ProgramaBecaId,
                command.PeriodoAcademicoId,
                ct);
            finVentanaRenovacion = await _calendarioPrograma.ObtenerFinVentanaRenovacionAsync(
                command.ProgramaBecaId,
                command.PeriodoAcademicoId,
                ct);
        }

        return await ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoHechoHistorialBecario,
            command.BecaId,
            command.PostulanteId,
            mensaje,
            async (contexto, token) =>
            {
                await ProyectarAsync(
                    TipoExpedienteDestinatario.Beca,
                    command.BecaId,
                    command.PostulanteId,
                    command.ProgramaBecaId,
                    command.PeriodoAcademicoId,
                    codigoExpediente: null,
                    contexto.AhoraUtc,
                    token);

                if (activacion)
                {
                    await RegistrarPlazoAsync(
                        contexto,
                        TipoPlazoVencimiento.EntregaReporteAcademico,
                        command.BecaId,
                        command.ProgramaBecaId,
                        command.BecaId,
                        command.PeriodoAcademicoId,
                        codigoExpediente: null,
                        fechaReporte,
                        reprogramarSiExiste: false,
                        token);

                    await RegistrarPlazoAsync(
                        contexto,
                        TipoPlazoVencimiento.SolicitudRenovacion,
                        command.BecaId,
                        command.ProgramaBecaId,
                        command.BecaId,
                        command.PeriodoAcademicoId,
                        codigoExpediente: null,
                        finVentanaRenovacion,
                        reprogramarSiExiste: false,
                        token);
                }
                else if (esBeca && estadoNuevo == EstadoBecaRenovada)
                {
                    CerrarPlazos(contexto, await _plazoVigiladoRepository.ListarPendientesPorReferenciaAsync(
                        TipoPlazoVencimiento.SolicitudRenovacion,
                        command.BecaId,
                        token));
                }
                else if (esBeca && estadoNuevo is EstadoBecaRevocada or EstadoBecaConcluida)
                {
                    CerrarPlazos(contexto, await _plazoVigiladoRepository.ListarPendientesPorBecaAsync(
                        command.BecaId,
                        token));
                }
                else if (tipoEntidad == EntidadHistorialOferta
                    && estadoNuevo != EstadoOfertaPendiente
                    && command.EntidadReferenciaId != Guid.Empty)
                {
                    CerrarPlazos(contexto, await _plazoVigiladoRepository.ListarPendientesPorReferenciaAsync(
                        TipoPlazoVencimiento.AceptacionOferta,
                        command.EntidadReferenciaId,
                        token));
                }
            },
            ct,
            deduplicarAvisoCiclo: esBeca && estadoNuevo is EstadoBecaSuspendida or EstadoBecaRevocada);
    }

    public async Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        NotificarOfertaBecaEmitidaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.BecaId, command.OfertaId);
        ExigirEvento(command.EventId, command.CorrelationId);

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return ResultadoProcesamientoHitoPostulante.Duplicado();
        }

        var expediente = (command.PostulacionId != Guid.Empty
                ? await _expedienteRepository.ObtenerAsync(TipoExpedienteDestinatario.Postulacion, command.PostulacionId, ct)
                : null)
            ?? await _expedienteRepository.ObtenerAsync(TipoExpedienteDestinatario.Beca, command.BecaId, ct)
            ?? throw new ExpedienteDestinatarioNoProyectadoException(
                $"Aún no se conoce el titular de la oferta {command.OfertaId:D}; se reintentará.");

        var fechaLimite = ConstructorMensajePostulante.AFechaCaracas(command.FechaVencimientoAceptacion);

        return await ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoOfertaBecaEmitida,
            command.BecaId,
            expediente.PostulanteId,
            ConstructorMensajePostulante.OfertaEmitida(command.OfertaId, fechaLimite),
            async (contexto, token) =>
            {
                await ProyectarAsync(
                    TipoExpedienteDestinatario.Beca,
                    command.BecaId,
                    expediente.PostulanteId,
                    command.ProgramaBecaId,
                    command.PeriodoAcademicoId,
                    expediente.CodigoExpediente,
                    contexto.AhoraUtc,
                    token);

                await RegistrarPlazoAsync(
                    contexto,
                    TipoPlazoVencimiento.AceptacionOferta,
                    command.OfertaId,
                    command.ProgramaBecaId,
                    command.BecaId,
                    command.PeriodoAcademicoId,
                    expediente.CodigoExpediente,
                    fechaLimite,
                    reprogramarSiExiste: false,
                    token);
            },
            ct);
    }

    public async Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        NotificarDesembolsoCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.BecaId, command.DesembolsoId);
        ExigirEvento(command.EventId, command.CorrelationId);

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return ResultadoProcesamientoHitoPostulante.Duplicado();
        }

        var expediente = await _expedienteRepository.ObtenerAsync(TipoExpedienteDestinatario.Beca, command.BecaId, ct)
            ?? throw new ExpedienteDestinatarioNoProyectadoException(
                $"Aún no se conoce el titular de la beca {command.BecaId:D}; se reintentará.");

        return await ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoDesembolso,
            command.BecaId,
            expediente.PostulanteId,
            ConstructorMensajePostulante.Desembolso(command.DesembolsoId, command.Exitoso),
            (_, _) => Task.CompletedTask,
            ct);
    }

    public Task<ResultadoProcesamientoHitoPostulante> EjecutarAsync(
        RegistrarRenovacionSolicitadaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ExigirIdentificadores(command.BecaId);

        return ProcesarAsync(
            command.EventId,
            command.CorrelationId,
            EventoRenovacionSolicitada,
            command.BecaId,
            postulanteId: null,
            mensaje: null,
            async (contexto, token) =>
            {
                CerrarPlazos(contexto, await _plazoVigiladoRepository.ListarPendientesPorReferenciaAsync(
                    TipoPlazoVencimiento.SolicitudRenovacion,
                    command.BecaId,
                    token));
            },
            ct);
    }

    // ---------------------------------------------------------------- núcleo

    private async Task<ResultadoProcesamientoHitoPostulante> ProcesarAsync(
        Guid eventId,
        Guid correlationId,
        string tipoEvento,
        Guid? becaId,
        Guid? postulanteId,
        MensajeHitoPostulante? mensaje,
        Func<ContextoHito, CancellationToken, Task> cambios,
        CancellationToken ct,
        bool deduplicarAvisoCiclo = false)
    {
        ExigirEvento(eventId, correlationId);

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(eventId, ct))
        {
            return ResultadoProcesamientoHitoPostulante.Duplicado();
        }

        string? advertencia = null;
        Guid usuarioId = Guid.Empty;
        DestinatarioCorreo? destinatario = null;

        if (postulanteId is { } postulante && postulante != Guid.Empty)
        {
            var resuelto = await _resolvedorUsuario.ResolverPorPostulanteIdAsync(postulante, ct);
            var usuarioSegunExpediente = resuelto is null
                ? await _directorioPostulantes.ObtenerUsuarioIdAsync(postulante, ct)
                : null;

            if (resuelto is null && usuarioSegunExpediente is { } usuarioExpediente && usuarioExpediente != Guid.Empty)
            {
                // Keycloak aún no tiene postulante_id: MS-POS indica el dueño del expediente y se registra el atributo.
                resuelto = await _resolvedorUsuario.ResolverPorUsuarioIdAsync(usuarioExpediente, ct);
                if (resuelto is not null)
                {
                    await _resolvedorUsuario.VincularPostulanteIdAsync(resuelto.UsuarioId, postulante, ct);
                }
                else
                {
                    usuarioId = usuarioExpediente;
                    advertencia = ResultadoProcesamientoHitoPostulante.AdvertenciaUsuarioSinCorreo;
                }
            }

            if (resuelto is null && usuarioId == Guid.Empty)
            {
                // Sin proveedor de identidad ni MS-POS (p. ej. entorno local) la bandeja usa el identificador del postulante.
                usuarioId = deduplicarAvisoCiclo ? Guid.Empty : postulante;
                advertencia = ResultadoProcesamientoHitoPostulante.AdvertenciaUsuarioNoResuelto;
            }
            else if (resuelto is not null)
            {
                usuarioId = resuelto.UsuarioId;
                destinatario = new DestinatarioCorreo(
                    resuelto.UsuarioId,
                    resuelto.CorreoElectronico ?? string.Empty,
                    resuelto.Activo);
            }
        }

        if (mensaje is null && advertencia is null && postulanteId is not null)
        {
            advertencia = ResultadoProcesamientoHitoPostulante.AdvertenciaHitoSinNotificacion;
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        Notificacion? notificacion = null;
        ContextoHito contexto = null!;

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                contexto = new ContextoHito(usuarioId, ahoraUtc);
                notificacion = null;

                // El historial sigue proyectando el expediente y cerrando plazos aunque el aviso
                // ya se haya generado al procesar la consecuencia académica.
                string? claveAviso = null;
                var notificar = mensaje is not null && usuarioId != Guid.Empty;
                if (deduplicarAvisoCiclo && notificar && becaId is { } beca)
                {
                    var clave = EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(correlationId, beca);
                    notificar = !await _eventosProcesadosRepository.ExisteAvisoCicloVidaBajoBloqueoAsync(clave, token);
                    claveAviso = notificar ? clave : null;
                }

                await _eventosProcesadosRepository.AgregarAsync(
                    EventoIntegracionProcesado.Crear(
                        eventId,
                        tipoEvento,
                        correlationId,
                        becaId,
                        claveDeduplicacionCorrelacion: claveAviso,
                        ahoraUtc),
                    token);

                await cambios(contexto, token);

                if (notificar && mensaje is not null)
                {
                    notificacion = Notificacion.CrearParaPostulante(
                        UuidV7.Nuevo(ahoraUtc),
                        usuarioId,
                        mensaje.TipoHito,
                        mensaje.Prioridad,
                        mensaje.Titulo,
                        mensaje.Mensaje,
                        mensaje.AccionEsperada,
                        mensaje.UrlAccion,
                        mensaje.EntidadTipo,
                        mensaje.EntidadId,
                        UsuarioSistema.Id,
                        ahoraUtc);

                    await _notificacionRepository.AgregarAsync(notificacion, token);
                }

                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            if (await _eventosProcesadosRepository.ExistePorEventIdAsync(eventId, ct))
            {
                return ResultadoProcesamientoHitoPostulante.Duplicado();
            }

            throw;
        }

        if (notificacion is not null && mensaje is not null)
        {
            await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacion,
                destinatario,
                _servicioCorreo,
                _unitOfWork,
                _timeProvider,
                ct,
                ConstructorMensajePostulante.ComponerCuerpoCorreo(mensaje));
        }

        return new ResultadoProcesamientoHitoPostulante(
            Procesado: true,
            OmitidoPorDuplicado: false,
            NotificacionesGeneradas: notificacion is null ? 0 : 1,
            contexto.PlazosRegistrados,
            contexto.PlazosCerrados,
            advertencia);
    }

    private async Task<ExpedienteDestinatario> ProyectarAsync(
        TipoExpedienteDestinatario tipo,
        Guid expedienteId,
        Guid postulanteId,
        Guid? programaBecaId,
        Guid? periodoAcademicoId,
        string? codigoExpediente,
        DateTimeOffset ahoraUtc,
        CancellationToken ct)
    {
        var existente = await _expedienteRepository.ObtenerAsync(tipo, expedienteId, ct);
        if (existente is not null)
        {
            existente.Completar(programaBecaId, periodoAcademicoId, codigoExpediente, UsuarioSistema.Id, ahoraUtc);
            return existente;
        }

        var nuevo = ExpedienteDestinatario.Registrar(
            UuidV7.Nuevo(ahoraUtc),
            tipo,
            expedienteId,
            postulanteId,
            programaBecaId,
            periodoAcademicoId,
            codigoExpediente,
            UsuarioSistema.Id,
            ahoraUtc);

        await _expedienteRepository.AgregarAsync(nuevo, ct);
        return nuevo;
    }

    private async Task RegistrarPlazoAsync(
        ContextoHito contexto,
        TipoPlazoVencimiento tipoPlazo,
        Guid referenciaId,
        Guid? programaBecaId,
        Guid? becaId,
        Guid? periodoAcademicoId,
        string? codigoExpediente,
        DateOnly? fechaLimite,
        bool reprogramarSiExiste,
        CancellationToken ct)
    {
        // Sin destinatario, programa o fecha no hay plazo que vigilar (RF-30 es tolerante a datos incompletos).
        if (contexto.UsuarioId == Guid.Empty
            || programaBecaId is not { } programa
            || programa == Guid.Empty
            || fechaLimite is not { } fecha
            || fecha < ConstructorMensajePostulante.AFechaCaracas(contexto.AhoraUtc))
        {
            return;
        }

        var existente = await _plazoVigiladoRepository.ObtenerPorClaveAsync(
            tipoPlazo,
            referenciaId,
            contexto.UsuarioId,
            ct);

        if (existente is not null)
        {
            if (reprogramarSiExiste && (existente.Cumplido || existente.FechaLimite != fecha))
            {
                existente.Reprogramar(fecha, contexto.AhoraUtc, UsuarioSistema.Id);
                contexto.PlazosRegistrados++;
            }

            return;
        }

        PlazoVigilado plazo;
        if (tipoPlazo == TipoPlazoVencimiento.EntregaReporteAcademico)
        {
            if (becaId is not { } beca || beca == Guid.Empty
                || periodoAcademicoId is not { } periodo || periodo == Guid.Empty)
            {
                return;
            }

            plazo = PlazoVigilado.RegistrarReporteAcademico(
                UuidV7.Nuevo(contexto.AhoraUtc),
                referenciaId,
                beca,
                periodo,
                programa,
                contexto.UsuarioId,
                fecha,
                UsuarioSistema.Id,
                contexto.AhoraUtc);
        }
        else
        {
            plazo = PlazoVigilado.RegistrarParaPostulante(
                UuidV7.Nuevo(contexto.AhoraUtc),
                tipoPlazo,
                referenciaId,
                contexto.UsuarioId,
                programa,
                becaId,
                periodoAcademicoId,
                codigoExpediente,
                fecha,
                UsuarioSistema.Id,
                contexto.AhoraUtc);
        }

        await _plazoVigiladoRepository.AgregarAsync(plazo, ct);
        contexto.PlazosRegistrados++;
    }

    private static void CerrarPlazos(ContextoHito contexto, IReadOnlyList<PlazoVigilado> pendientes)
    {
        foreach (var plazo in pendientes)
        {
            plazo.MarcarCumplido(contexto.AhoraUtc, UsuarioSistema.Id);
            contexto.PlazosCerrados++;
        }
    }

    private static void ExigirEvento(Guid eventId, Guid correlationId)
    {
        if (eventId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de evento es obligatorio.");
        }

        if (correlationId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de correlación es obligatorio.");
        }
    }

    private static void ExigirIdentificadores(params Guid[] identificadores)
    {
        if (identificadores.Any(id => id == Guid.Empty))
        {
            throw new NotificacionComiteInvalidaException(
                "Los identificadores del expediente y de su titular son obligatorios.");
        }
    }

    private static string Normalizar(string? codigo) =>
        (codigo ?? string.Empty).Trim().ToUpperInvariant();

    private sealed class ContextoHito(Guid usuarioId, DateTimeOffset ahoraUtc)
    {
        public Guid UsuarioId { get; } = usuarioId;

        public DateTimeOffset AhoraUtc { get; } = ahoraUtc;

        public int PlazosRegistrados { get; set; }

        public int PlazosCerrados { get; set; }
    }
}
