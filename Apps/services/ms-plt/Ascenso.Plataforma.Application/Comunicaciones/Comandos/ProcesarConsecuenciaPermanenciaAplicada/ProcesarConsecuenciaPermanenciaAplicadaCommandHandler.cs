using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarConsecuenciaPermanenciaAplicada;

/// <summary>
/// Procesa idempotentemente <c>ConsecuenciaPermanenciaAplicada</c> sin mutar estados de beca:
/// notifica <c>LLAMADO_ATENCION</c> si <c>PostulanteEstudianteId</c> está presente y aplica deduplicación
/// por <c>(correlationId, becaId)</c> para <c>SUSPENSION</c> y <c>REVOCACION</c>.
/// </summary>
public sealed class ProcesarConsecuenciaPermanenciaAplicadaCommandHandler
{
    public const string NombreTipoEvento = "ConsecuenciaPermanenciaAplicada";
    public const string ConsecuenciaLlamadoAtencion = "LLAMADO_ATENCION";
    public const string ConsecuenciaSuspension = "SUSPENSION";
    public const string ConsecuenciaRevocacion = "REVOCACION";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorUsuarioPostulante _usuarios;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly TimeProvider _timeProvider;

    public ProcesarConsecuenciaPermanenciaAplicadaCommandHandler(
        IEventoIntegracionProcesadoRepository eventosProcesadosRepository,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IResolvedorUsuarioPostulante usuarios,
        IServicioCorreoElectronico servicioCorreo,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(eventosProcesadosRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _eventosProcesadosRepository = eventosProcesadosRepository;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _usuarios = usuarios;
        _servicioCorreo = servicioCorreo;
        _timeProvider = timeProvider;
    }

    public async Task<ResultadoProcesamientoEventoAcademico> EjecutarAsync(
        ProcesarConsecuenciaPermanenciaAplicadaCommand command,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.EventId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de evento es obligatorio.");
        }

        if (command.CorrelationId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException("El identificador de correlación es obligatorio.");
        }

        if (command.EvaluacionPermanenciaId == Guid.Empty
            || command.ReporteAcademicoId == Guid.Empty
            || command.BecaId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException(
                "Los identificadores de evaluación de permanencia, reporte académico y beca son obligatorios.");
        }

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return new ResultadoProcesamientoEventoAcademico(
                Procesado: false,
                OmitidoPorDuplicado: true,
                PlazosCerrados: 0,
                NotificacionesGeneradas: 0);
        }

        var consecuencia = (command.ConsecuenciaAplicada ?? string.Empty).Trim().ToUpperInvariant();
        var ahoraUtc = _timeProvider.GetUtcNow();

        var esCicloVidaBeca = consecuencia is ConsecuenciaSuspension or ConsecuenciaRevocacion;
        var esLlamadoAtencion = string.Equals(consecuencia, ConsecuenciaLlamadoAtencion, StringComparison.Ordinal);

        var claveCiclo = esCicloVidaBeca
            ? EventoIntegracionProcesado.ConstruirClaveDeduplicacionCicloVidaBeca(command.CorrelationId, command.BecaId)
            : null;
        var omitidoPorCorrelacion = claveCiclo is not null
            && await _eventosProcesadosRepository.ExistePorClaveAsync(claveCiclo, ct);

        // Resolver antes de la transacción. Una dependencia caída permite reintentar el mismo evento.
        UsuarioPostulanteResuelto? titular = null;
        string? codigoAdvertencia = null;
        if (!esLlamadoAtencion && !esCicloVidaBeca)
        {
            codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaConsecuenciaNoReconocida;
        }
        else if (!omitidoPorCorrelacion)
        {
            if (command.PostulanteEstudianteId is { } postulanteId && postulanteId != Guid.Empty)
            {
                titular = await _usuarios.ResolverPorPostulanteIdAsync(postulanteId, ct);
            }

            if (titular is null || titular.UsuarioId == Guid.Empty)
            {
                codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble;
            }
        }

        Notificacion? notificacionCreada = null;
        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                if (claveCiclo is not null && !omitidoPorCorrelacion && codigoAdvertencia is null)
                {
                    omitidoPorCorrelacion = await _eventosProcesadosRepository.ExisteAvisoCicloVidaBajoBloqueoAsync(claveCiclo, token);
                }

                notificacionCreada = !omitidoPorCorrelacion && codigoAdvertencia is null && titular is not null
                    ? CrearNotificacionConsecuencia(command, titular.UsuarioId, consecuencia, ahoraUtc)
                    : null;
                var eventoProcesado = EventoIntegracionProcesado.Crear(
                    command.EventId,
                    NombreTipoEvento,
                    command.CorrelationId,
                    command.BecaId,
                    notificacionCreada is null ? null : claveCiclo,
                    ahoraUtc);

                await _eventosProcesadosRepository.AgregarAsync(eventoProcesado, token);

                if (notificacionCreada is not null)
                {
                    await _notificacionRepository.AgregarAsync(notificacionCreada, token);
                }

                await _unitOfWork.GuardarCambiosAsync(token);
            }, ct);
        }
        catch (ExcepcionConflictoConcurrencia)
        {
            if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
            {
                return new ResultadoProcesamientoEventoAcademico(
                    Procesado: false,
                    OmitidoPorDuplicado: true,
                    PlazosCerrados: 0,
                    NotificacionesGeneradas: 0);
            }

            throw;
        }

        if (notificacionCreada is not null && titular is not null)
        {
            var destinatario = new DestinatarioCorreo(
                titular.UsuarioId, titular.CorreoElectronico ?? string.Empty, titular.Activo);

            await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacionCreada,
                destinatario,
                _servicioCorreo,
                _unitOfWork,
                _timeProvider,
                ct);
        }

        return new ResultadoProcesamientoEventoAcademico(
            Procesado: true,
            OmitidoPorDuplicado: false,
            PlazosCerrados: 0,
            NotificacionesGeneradas: notificacionCreada is null ? 0 : 1,
            OmitidoPorCorrelacion: omitidoPorCorrelacion,
            CodigoAdvertencia: codigoAdvertencia);
    }

    private static Notificacion CrearNotificacionConsecuencia(
        ProcesarConsecuenciaPermanenciaAplicadaCommand command,
        Guid usuarioId,
        string consecuenciaNormalizada,
        DateTimeOffset ahoraUtc)
    {
        var titulo = consecuenciaNormalizada switch
        {
            ConsecuenciaLlamadoAtencion => "Notificación de llamado de atención académico",
            ConsecuenciaSuspension => "Notificación de consecuencia académica: suspensión",
            ConsecuenciaRevocacion => "Notificación de consecuencia académica: revocación",
            _ => "Notificación de consecuencia académica"
        };

        var refEvaluacion = FormateadorReferenciaCorreo.Formatear(
            FormateadorReferenciaCorreo.PrefijoEvaluacion,
            command.EvaluacionPermanenciaId);
        var refReporte = FormateadorReferenciaCorreo.Formatear(
            FormateadorReferenciaCorreo.PrefijoReporte,
            command.ReporteAcademicoId);
        var refBeca = FormateadorReferenciaCorreo.Formatear(
            FormateadorReferenciaCorreo.PrefijoBeca,
            command.BecaId);

        var mensaje =
            $"Se aplicó la consecuencia {consecuenciaNormalizada} en la evaluación de permanencia {refEvaluacion} "
            + $"del reporte académico {refReporte} correspondiente a tu beca {refBeca}. "
            + "Consulta el detalle en la sección «Mis becas» del portal.";

        return Notificacion.CrearParaSeguimientoAcademico(
            UuidV7.Nuevo(ahoraUtc),
            usuarioId,
            TipoHitoNotificacion.ConsecuenciaPermanenciaAplicada,
            PrioridadNotificacion.Alta,
            titulo,
            mensaje,
            accionEsperada: "Revisar el detalle de la consecuencia de permanencia",
            urlAccion: null,
            Notificacion.EntidadTipoBeca,
            command.BecaId,
            UsuarioSistema.Id,
            ahoraUtc);
    }
}
