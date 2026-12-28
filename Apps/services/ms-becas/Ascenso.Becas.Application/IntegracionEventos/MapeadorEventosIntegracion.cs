using Ascenso.Becas.Domain.Comun;
using Ascenso.Becas.Domain.Desembolsos.Eventos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Eventos;
using Ascenso.Becas.Domain.Pausas.Eventos;
using Ascenso.Becas.Domain.Renovacion.Eventos;
using Ascenso.Becas.Domain.SeguimientoAcademico.Eventos;

namespace Ascenso.Becas.Application.IntegracionEventos;

/// <summary>
/// Traduce los eventos de dominio de otorgamiento a los contratos de
/// integración envueltos en <see cref="EventoIntegracion{T}"/>. El mapeo es
/// explícito para que un evento nuevo no se publique por accidente con un
/// contrato incompleto.
/// </summary>
public static class MapeadorEventosIntegracion
{
    public const string Productor = "ms-bec";

    public static object Mapear(IDomainEvent evento, int aggregateVersion = 0)
    {
        ArgumentNullException.ThrowIfNull(evento);

        return evento switch
        {
            HistorialEstadoBecaRegistradoEvento item => Envolver(item, item.BecaId,
                new HechoHistorialBecario(item.HistorialId,
                    item.PostulanteEstudianteId, item.CadenaBecaId,
                    item.BecaId, item.ProgramaBecaId, item.PeriodoAcademicoId,
                    item.TipoEntidad, item.EntidadReferenciaId,
                    item.EstadoAnterior, item.EstadoNuevo, item.UsuarioAutorId,
                    item.MotivoJustificado, item.TieneJustificacionDetallada,
                    item.AutorizacionOtpId,
                    item.EstadoTerminalIrreversible), aggregateVersion),
            PausaBecaSolicitadaEvento item => Envolver(item, item.PausaId,
                new PausaBecaSolicitada(item.PausaId, item.BecaId,
                    item.TipoPausa.ACodigo(), item.DuracionPeriodosSolicitada,
                    item.FechaInicio, item.FechaFinEstimada), aggregateVersion),
            PausaBecaAprobadaEvento item => Envolver(item, item.PausaId,
                new PausaBecaAprobada(item.PausaId, item.BecaId,
                    item.SuspensionId, item.FechaRevisionObligatoria), aggregateVersion),
            BecaReactivadaTrasPausaEvento item => Envolver(item, item.PausaId,
                new BecaReactivadaTrasPausa(item.PausaId, item.BecaId,
                    item.SuspensionId, item.ReporteAcademicoId,
                    item.EvaluacionPermanenciaId), aggregateVersion),
            RenovacionBecaAprobadaEvento item => Envolver(item,
                item.SolicitudRenovacionId,
                new RenovacionBecaAprobada(item.SolicitudRenovacionId,
                    item.BecaAnteriorId, item.BecaSucesoraId,
                    item.CadenaBecaId, item.PeriodoOrigenId,
                    item.PeriodoNuevoId), aggregateVersion),
            BecaActivadaNuevoPeriodoEvento item => Envolver(item, item.BecaId,
                new BecaActivadaNuevoPeriodo(item.BecaId, item.BecaAnteriorId,
                    item.CadenaBecaId, item.PeriodoNuevoId), aggregateVersion),
            RenovacionBecaSolicitadaEvento item => Envolver(item,
                item.SolicitudRenovacionId,
                new RenovacionBecaSolicitada(item.SolicitudRenovacionId,
                    item.BecaId, item.PeriodoOrigenId,
                    item.PeriodoSolicitadoId), aggregateVersion),
            BecaConcluidaPorVencimientoRenovacionEvento item => Envolver(item,
                item.BecaId,
                new BecaConcluidaPorVencimientoRenovacion(item.BecaId,
                    item.CadenaBecaId, item.ProgramaBecaId,
                    item.PeriodoOrigenId, item.PeriodoSolicitadoId),
                aggregateVersion),
            ReporteAcademicoEntregadoEvento item => Envolver(item, item.ReporteAcademicoId,
                new ReporteAcademicoEntregado(item.ReporteAcademicoId, item.BecaId,
                    item.PeriodoAcademicoId, item.FechaLimitePeriodo, item.EntregaTardia,
                    item.PostulanteEstudianteId),
                aggregateVersion),
            AlertaReporteAcademicoTardioEvento item => Envolver(item, item.ReporteAcademicoId,
                new AlertaReporteAcademicoTardio(item.ReporteAcademicoId, item.BecaId,
                    item.ProgramaBecaId, item.PeriodoAcademicoId, item.FechaLimitePeriodo),
                aggregateVersion),
            EvaluacionPermanenciaRegistradaEvento item => Envolver(item, item.ReporteAcademicoId,
                new EvaluacionPermanenciaRegistrada(item.EvaluacionPermanenciaId,
                    item.ReporteAcademicoId, item.BecaId, item.CumpleCondiciones,
                    item.ConsecuenciaRecomendada?.ACodigo(), item.ProgramaBecaId), aggregateVersion),
            ConsecuenciaPermanenciaAplicadaEvento item => Envolver(item, item.ReporteAcademicoId,
                new ConsecuenciaPermanenciaAplicada(item.EvaluacionPermanenciaId,
                    item.ReporteAcademicoId, item.BecaId,
                    item.ConsecuenciaAplicada.ACodigo(), item.PostulanteEstudianteId), aggregateVersion),
            DesembolsosBecaSuspendidosEvento item => Envolver(item, item.BecaId,
                new DesembolsosBecaSuspendidos(item.BecaId, item.SuspensionId,
                    item.ProgramaBecaId, item.PeriodoAcademicoId, item.SaldoPendiente,
                    item.FechaRevisionProgramada), aggregateVersion),
            DesembolsosBecaReanudadosEvento item => Envolver(item, item.BecaId,
                new DesembolsosBecaReanudados(item.BecaId, item.SuspensionId,
                    item.ProgramaBecaId, item.PeriodoAcademicoId, item.SaldoPendiente), aggregateVersion),
            BecaRevocadaDefinitivamenteEvento item => Envolver(item, item.BecaId,
                new BecaRevocadaDefinitivamente(item.BecaId, item.ProgramaBecaId,
                    item.PeriodoAcademicoId, EstadoBeca.Revocada.ACodigo(),
                    TipoCierreBeca.RevocacionDefinitiva.ACodigo()), aggregateVersion),
            DesembolsoProgramadoEvento item => Envolver(item, item.BecaId,
                new DesembolsoProgramado(item.BecaId, item.CalendarioId, item.DesembolsoId), aggregateVersion),
            DesembolsoConfirmadoConOtpEvento item => Envolver(item, item.BecaId,
                new DesembolsoConfirmadoConOTP(item.BecaId, item.CalendarioId, item.DesembolsoId), aggregateVersion),
            DesembolsoFallidoEvento item => Envolver(item, item.BecaId,
                new DesembolsoFallido(item.BecaId, item.CalendarioId, item.DesembolsoId), aggregateVersion),
            DesembolsoDevueltoEvento item => Envolver(item, item.BecaId,
                new DesembolsoDevuelto(item.BecaId, item.CalendarioId, item.DesembolsoId), aggregateVersion),
            DesembolsoReintentadoEvento item => Envolver(item, item.BecaId,
                new DesembolsoReintentado(item.BecaId, item.CalendarioId, item.DesembolsoId), aggregateVersion),
            DesembolsoCanceladoEvento item => Envolver(item, item.BecaId,
                new DesembolsoCancelado(item.BecaId, item.CalendarioId, item.DesembolsoId), aggregateVersion),
            OfertaBecaEmitidaEvento emitida => Envolver(
                emitida,
                emitida.BecaId,
                new OfertaBecaEmitida(
                    emitida.BecaId,
                    emitida.OfertaId,
                    emitida.PostulacionId,
                    emitida.ProgramaBecaId,
                    emitida.PeriodoAcademicoId,
                    emitida.FechaVencimientoAceptacion,
                    EstadoOferta.PendienteRespuesta.ACodigo()),
                aggregateVersion),

            BecaActivadaEvento activada => Envolver(
                activada,
                activada.BecaId,
                new BecaActivada(
                    activada.BecaId,
                    activada.OfertaId,
                    activada.PostulacionId,
                    activada.ProgramaBecaId,
                    activada.PeriodoAcademicoId,
                    EstadoBeca.Activa.ACodigo(),
                    activada.PostulanteEstudianteId),
                aggregateVersion),

            OfertaBecaRechazadaEvento rechazada => Envolver(
                rechazada,
                rechazada.BecaId,
                new OfertaBecaRechazada(
                    rechazada.BecaId,
                    rechazada.OfertaId,
                    rechazada.PostulacionId,
                    rechazada.ProgramaBecaId,
                    rechazada.PeriodoAcademicoId,
                    EstadoOferta.RechazadaPorPostulante.ACodigo(),
                    TipoCierreBeca.OfertaRechazada.ACodigo()),
                aggregateVersion),

            OfertaBecaAnuladaEvento anulada => Envolver(
                anulada,
                anulada.BecaId,
                new OfertaBecaAnulada(
                    anulada.BecaId,
                    anulada.OfertaId,
                    anulada.PostulacionId,
                    anulada.ProgramaBecaId,
                    anulada.PeriodoAcademicoId,
                    EstadoOferta.AnuladaPorCoordinacion.ACodigo(),
                    TipoCierreBeca.OfertaAnulada.ACodigo()),
                aggregateVersion),

            OfertaBecaExpiradaEvento expirada => Envolver(
                expirada,
                expirada.BecaId,
                new OfertaBecaExpirada(
                    expirada.BecaId,
                    expirada.OfertaId,
                    expirada.PostulacionId,
                    expirada.ProgramaBecaId,
                    expirada.PeriodoAcademicoId,
                    EstadoOferta.Expirada.ACodigo(),
                    TipoCierreBeca.OfertaExpirada.ACodigo()),
                aggregateVersion),

            CompromisoBecarioCargadoEvento cargado => Envolver(
                cargado,
                cargado.BecaId,
                new CompromisoBecarioCargado(
                    cargado.BecaId,
                    cargado.CompromisoId,
                    cargado.NumeroIntentoCarga,
                    EstadoCompromiso.EnRevision.ACodigo()),
                aggregateVersion),

            CompromisoBecarioAprobadoEvento aprobado => Envolver(
                aprobado,
                aprobado.BecaId,
                new CompromisoBecarioAprobado(
                    aprobado.BecaId,
                    aprobado.CompromisoId,
                    EstadoCompromiso.Aprobado.ACodigo()),
                aggregateVersion),

            CompromisoBecarioRechazadoEvento rechazado => Envolver(
                rechazado,
                rechazado.BecaId,
                new CompromisoBecarioRechazado(
                    rechazado.BecaId,
                    rechazado.CompromisoId,
                    EstadoCompromiso.Rechazado.ACodigo()),
                aggregateVersion),

            _ => throw new InvalidOperationException(
                $"No existe contrato de integración para el evento '{evento.GetType().Name}'.")
        };
    }

    private static EventoIntegracion<TPayload> Envolver<TPayload>(
        IDomainEvent evento,
        Guid aggregateId,
        TPayload payload,
        int aggregateVersion)
        => new()
        {
            EventId = evento.EventId,
            OccurredAt = evento.OccurredAt,
            CorrelationId = evento.CorrelationId,
            Producer = Productor,
            AggregateId = aggregateId,
            AggregateVersion = aggregateVersion,
            AccionEsperada = AccionEsperadaPara(payload),
            Payload = payload
        };

    private static string? AccionEsperadaPara<TPayload>(TPayload payload)
        => payload switch
        {
            OfertaBecaEmitida => "RESPONDER_OFERTA",
            BecaActivada => "NINGUNA",
            CompromisoBecarioCargado => "ESPERAR_REVISION",
            CompromisoBecarioAprobado => "NINGUNA",
            CompromisoBecarioRechazado => "CORREGIR_COMPROMISO",
            DesembolsoConfirmadoConOTP => "NINGUNA",
            DesembolsosBecaSuspendidos => "CONSULTAR_REQUISITOS_REANUDACION",
            DesembolsosBecaReanudados => "NINGUNA",
            ReporteAcademicoEntregado => "NINGUNA",
            RenovacionBecaSolicitada => "ESPERAR_EVALUACION",
            RenovacionBecaAprobada => "NINGUNA",
            BecaActivadaNuevoPeriodo => "REVISAR_CONDICIONES_NUEVO_PERIODO",
            PausaBecaSolicitada => "ESPERAR_EVALUACION",
            PausaBecaAprobada => "CUMPLIR_REQUISITOS_REACTIVACION",
            BecaReactivadaTrasPausa => "NINGUNA",
            _ => null
        };
}
