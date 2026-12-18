using Ascenso.Postulaciones.Application.IntegracionEventos;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Mensajeria;

/// <summary>
/// Adaptador sin operación para eventos del comité cuando <c>Mensajeria:Habilitada</c> es <c>false</c>.
/// </summary>
public sealed class PublicadorEventosComiteSinOperacion : IPublicadorEventosComite
{
    public Task PublicarEvaluadoresAsignadosAsync(
        EvaluadoresAsignadosAPostulacionPayload payload,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublicarEvaluacionCompletadaAsync(
        EvaluacionCompletadaPayload payload,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task PublicarAsignacionDesasignadaPorConflictoAsync(
        AsignacionEvaluacionDesasignadaPorConflictoPayload payload,
        CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
