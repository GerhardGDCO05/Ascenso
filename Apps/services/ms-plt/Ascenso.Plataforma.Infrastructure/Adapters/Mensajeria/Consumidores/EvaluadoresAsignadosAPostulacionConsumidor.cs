using Ascenso.Plataforma.Application.Comunicaciones.Comandos.NotificarAsignacionEvaluadores;
using Ascenso.Plataforma.Application.IntegracionEventos;
using MassTransit;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Mensajeria.Consumidores;

/// <summary>
/// Consumidor MassTransit del evento <c>EvaluadoresAsignadosAPostulacion</c> publicado por <c>MS-POS</c> (HU 31.1).
/// </summary>
public sealed class EvaluadoresAsignadosAPostulacionConsumidor
    : IConsumer<EventoIntegracion<EvaluadoresAsignadosAPostulacionPayload>>
{
    private readonly NotificarAsignacionEvaluadoresCommandHandler _handler;

    public EvaluadoresAsignadosAPostulacionConsumidor(
        NotificarAsignacionEvaluadoresCommandHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    public async Task Consume(ConsumeContext<EventoIntegracion<EvaluadoresAsignadosAPostulacionPayload>> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var payload = context.Message?.Payload;
        if (payload is null || payload.Asignaciones is null || payload.Asignaciones.Count == 0)
        {
            return;
        }

        var items = payload.Asignaciones
            .Select(a => new AsignacionEvaluadorItem(
                a.AsignacionEvaluacionId,
                a.EvaluadorId,
                a.CodigoExpediente))
            .ToArray();

        var command = new NotificarAsignacionEvaluadoresCommand(
            payload.ConvocatoriaId,
            payload.ProgramaBecaId,
            payload.NombrePrograma,
            payload.FechaLimiteEvaluacion,
            payload.Motivo,
            items);

        await _handler.EjecutarAsync(command, context.CancellationToken);
    }
}
