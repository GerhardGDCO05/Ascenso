using Ascenso.Postulaciones.Domain.Postulaciones.Eventos;

namespace Ascenso.Postulaciones.Domain.Interfaces;

/// <summary>
/// Puerto asíncrono para publicar eventos de integración del ciclo de vida de la postulación
/// después de confirmar la transacción local (hacia MS-PLT y consumidores de elegibilidad/notificación).
/// </summary>
public interface IPublicadorEventosPostulacion
{
    Task PublicarPostulacionRecibidaAsync(
        PostulacionRecibidaEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarDocumentoRechazadoAsync(
        DocumentoPostulacionRechazadoEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarDocumentoSubsanadoAsync(
        DocumentoPostulacionSubsanadoEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarSubsanacionReabiertaAsync(
        SubsanacionDocumentalReabiertaEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarPostulacionDictaminadaNoElegibleAsync(
        PostulacionDictaminadaNoElegibleEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarPostulacionElegibleParaEvaluacionAsync(
        PostulacionElegibleParaEvaluacionEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarElegibilidadAnuladaPorExcepcionAsync(
        ElegibilidadAnuladaPorExcepcionEvento evento,
        CancellationToken cancellationToken = default);

    Task PublicarPostulacionRetiradaVoluntariamenteAsync(
        PostulacionRetiradaVoluntariamenteEvento evento,
        CancellationToken cancellationToken = default);
}
