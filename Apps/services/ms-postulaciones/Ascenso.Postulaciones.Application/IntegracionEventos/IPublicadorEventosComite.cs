namespace Ascenso.Postulaciones.Application.IntegracionEventos;

/// <summary>
/// Puerto de salida dedicado para publicar eventos asíncronos del ciclo de evaluación del comité
/// hacia <c>MS-PLT</c> (RF-31 / INT-05, INT-13, INT-16), sin acoplar ni alterar los eventos de RF-04.
/// </summary>
public interface IPublicadorEventosComite
{
    Task PublicarEvaluadoresAsignadosAsync(
        EvaluadoresAsignadosAPostulacionPayload payload,
        CancellationToken cancellationToken = default);

    Task PublicarEvaluacionCompletadaAsync(
        EvaluacionCompletadaPayload payload,
        CancellationToken cancellationToken = default);

    Task PublicarAsignacionDesasignadaPorConflictoAsync(
        AsignacionEvaluacionDesasignadaPorConflictoPayload payload,
        CancellationToken cancellationToken = default);
}
