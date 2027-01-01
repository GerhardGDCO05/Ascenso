using System.Globalization;
using Ascenso.Plataforma.Application.Comunicaciones.DTOs;
using Ascenso.Plataforma.Application.Comunicaciones.Interfaces;
using Ascenso.Plataforma.Application.Comunicaciones.Servicios;
using Ascenso.Plataforma.Domain.Comun;
using Ascenso.Plataforma.Domain.Comunicaciones.Agregados;
using Ascenso.Plataforma.Domain.Comunicaciones.Entidades;
using Ascenso.Plataforma.Domain.Comunicaciones.Enums;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Application.Comunicaciones.Comandos.ProcesarReporteAcademicoEntregado;

/// <summary>
/// Cierra los <see cref="PlazoVigilado"/> activos de entrega de reporte académico para <c>(BecaId, PeriodoAcademicoId)</c>
/// y genera la notificación de confirmación cuando existe un destinatario resoluble, garantizando deduplicación por <c>eventId</c> (RN-PLT-06).
/// </summary>
public sealed class ProcesarReporteAcademicoEntregadoCommandHandler
{
    public const string NombreTipoEvento = "ReporteAcademicoEntregado";

    private readonly IEventoIntegracionProcesadoRepository _eventosProcesadosRepository;
    private readonly IPlazoVigiladoRepository _plazoVigiladoRepository;
    private readonly INotificacionRepository _notificacionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IResolvedorDestinatarioCorreo _resolvedorCorreo;
    private readonly IServicioCorreoElectronico _servicioCorreo;
    private readonly IResolvedorUsuarioPostulante _usuarios;
    private readonly TimeProvider _timeProvider;

    public ProcesarReporteAcademicoEntregadoCommandHandler(
        IEventoIntegracionProcesadoRepository eventosProcesadosRepository,
        IPlazoVigiladoRepository plazoVigiladoRepository,
        INotificacionRepository notificacionRepository,
        IUnitOfWork unitOfWork,
        IResolvedorDestinatarioCorreo resolvedorCorreo,
        IServicioCorreoElectronico servicioCorreo,
        TimeProvider timeProvider,
        IResolvedorUsuarioPostulante usuarios)
    {
        ArgumentNullException.ThrowIfNull(eventosProcesadosRepository);
        ArgumentNullException.ThrowIfNull(plazoVigiladoRepository);
        ArgumentNullException.ThrowIfNull(notificacionRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(resolvedorCorreo);
        ArgumentNullException.ThrowIfNull(servicioCorreo);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _eventosProcesadosRepository = eventosProcesadosRepository;
        _plazoVigiladoRepository = plazoVigiladoRepository;
        _notificacionRepository = notificacionRepository;
        _unitOfWork = unitOfWork;
        _resolvedorCorreo = resolvedorCorreo;
        _servicioCorreo = servicioCorreo;
        _timeProvider = timeProvider;
        _usuarios = usuarios ?? throw new ArgumentNullException(nameof(usuarios));
    }

    public async Task<ResultadoProcesamientoEventoAcademico> EjecutarAsync(
        ProcesarReporteAcademicoEntregadoCommand command,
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

        if (command.ReporteAcademicoId == Guid.Empty
            || command.BecaId == Guid.Empty
            || command.PeriodoAcademicoId == Guid.Empty)
        {
            throw new NotificacionComiteInvalidaException(
                "Los identificadores de reporte académico, beca y periodo académico son obligatorios.");
        }

        if (await _eventosProcesadosRepository.ExistePorEventIdAsync(command.EventId, ct))
        {
            return new ResultadoProcesamientoEventoAcademico(
                Procesado: false,
                OmitidoPorDuplicado: true,
                PlazosCerrados: 0,
                NotificacionesGeneradas: 0);
        }

        // El expediente de MS-POS y el sujeto de Keycloak tienen identificadores distintos.
        var titular = command.PostulanteEstudianteId is Guid postulanteId && postulanteId != Guid.Empty
            ? await _usuarios.ResolverPorPostulanteIdAsync(postulanteId, ct)
            : null;
        var ahoraUtc = _timeProvider.GetUtcNow();
        var plazosCerrados = 0;
        var notificacionesCreadas = new List<Notificacion>();
        string? codigoAdvertencia = null;

        try
        {
            await _unitOfWork.EjecutarEnTransaccionAsync(async token =>
            {
                var eventoProcesado = EventoIntegracionProcesado.Crear(
                    command.EventId,
                    NombreTipoEvento,
                    command.CorrelationId,
                    command.BecaId,
                    claveDeduplicacionCorrelacion: null,
                    ahoraUtc);

                await _eventosProcesadosRepository.AgregarAsync(eventoProcesado, token);

                var plazosPendientes = await _plazoVigiladoRepository.ListarPendientesPorBecaYPeriodoAsync(
                    command.BecaId,
                    command.PeriodoAcademicoId,
                    token);

                foreach (var plazo in plazosPendientes)
                {
                    plazo.MarcarCumplido(ahoraUtc, UsuarioSistema.Id);
                    plazosCerrados++;
                }

                var destinatarios = ResolverDestinatarios(titular, command.PostulanteEstudianteId, plazosPendientes);
                if (destinatarios.Count == 0)
                {
                    codigoAdvertencia = ResultadoProcesamientoEventoAcademico.AdvertenciaDestinatarioNoResoluble;
                }
                else
                {
                    var fechaLimiteTexto = command.FechaLimitePeriodo.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                    var refReporte = FormateadorReferenciaCorreo.Formatear(
                        FormateadorReferenciaCorreo.PrefijoReporte,
                        command.ReporteAcademicoId);
                    var refBeca = FormateadorReferenciaCorreo.Formatear(
                        FormateadorReferenciaCorreo.PrefijoBeca,
                        command.BecaId);
                    var refPeriodo = FormateadorReferenciaCorreo.Formatear(
                        FormateadorReferenciaCorreo.PrefijoPeriodo,
                        command.PeriodoAcademicoId);
                    var titulo = "Confirmación de recepción de reporte académico";
                    var mensaje =
                        $"Confirmamos la recepción de tu reporte académico {refReporte} "
                        + $"para la beca {refBeca} en el periodo académico {refPeriodo} "
                        + $"(fecha límite {fechaLimiteTexto}). Puedes consultar su estado en la sección «Mis becas» del portal.";

                    foreach (var destinatarioId in destinatarios)
                    {
                        var notificacion = Notificacion.CrearParaSeguimientoAcademico(
                            UuidV7.Nuevo(ahoraUtc),
                            destinatarioId,
                            TipoHitoNotificacion.ReporteAcademicoEntregado,
                            PrioridadNotificacion.Normal,
                            titulo,
                            mensaje,
                            accionEsperada: "Consultar el estado del reporte académico",
                            urlAccion: null,
                            Notificacion.EntidadTipoReporteAcademico,
                            command.ReporteAcademicoId,
                            UsuarioSistema.Id,
                            ahoraUtc);

                        await _notificacionRepository.AgregarAsync(notificacion, token);
                        notificacionesCreadas.Add(notificacion);
                    }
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

        foreach (var notificacion in notificacionesCreadas)
        {
            var destinatario = await ResolverCorreoAsync(notificacion.UsuarioDestinatarioId, titular, ct);

            await EntregaCorreoHelper.IntentarEntregarCorreoAsync(
                notificacion,
                destinatario,
                _servicioCorreo,
                _unitOfWork,
                _timeProvider,
                ct);
        }

        return new ResultadoProcesamientoEventoAcademico(
            Procesado: true,
            OmitidoPorDuplicado: false,
            PlazosCerrados: plazosCerrados,
            NotificacionesGeneradas: notificacionesCreadas.Count,
            CodigoAdvertencia: codigoAdvertencia);
    }

    private async Task<DestinatarioCorreo?> ResolverCorreoAsync(
        Guid usuarioId, UsuarioPostulanteResuelto? titular, CancellationToken ct)
    {
        if (titular is null)
        {
            // Eventos anteriores sin postulante: conservar el destinatario local del plazo.
            var local = await _resolvedorCorreo.ResolverPorUsuarioIdAsync(usuarioId, ct);
            if (local is not null)
            {
                return local;
            }

            try
            {
                titular = await _usuarios.ResolverPorUsuarioIdAsync(usuarioId, ct);
            }
            catch (DependenciaNoDisponibleException)
            {
                // El plazo ya está cerrado. El helper registra el envío fallido sin repetir el evento.
                return null;
            }
        }

        return titular?.UsuarioId == usuarioId
            ? new DestinatarioCorreo(usuarioId, titular.CorreoElectronico ?? string.Empty, titular.Activo)
            : null;
    }

    private static List<Guid> ResolverDestinatarios(
        UsuarioPostulanteResuelto? titular,
        Guid? postulanteEstudianteId,
        IReadOnlyList<PlazoVigilado> plazosCerrados)
    {
        if (titular is not null)
        {
            return titular.UsuarioId == Guid.Empty ? [] : [titular.UsuarioId];
        }

        return plazosCerrados
            .Select(p => p.UsuarioDestinatarioId)
            .Where(id => id != Guid.Empty && id != postulanteEstudianteId)
            .Distinct()
            .ToList();
    }
}
