using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Convocatorias.Consultas.ConsultarConvocatoriasAbiertas;

public sealed class ConsultarConvocatoriasAbiertasQueryHandler
{
    private readonly IConvocatoriasClient _convocatoriasClient;
    private readonly TimeProvider _timeProvider;

    public ConsultarConvocatoriasAbiertasQueryHandler(
        IConvocatoriasClient convocatoriasClient,
        TimeProvider timeProvider)
    {
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<IReadOnlyList<ConvocatoriaAbiertaDto>> HandleAsync(
        ConsultarConvocatoriasAbiertasQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var ahora = _timeProvider.GetUtcNow();
        var abiertas = await _convocatoriasClient.ConsultarAbiertasAsync(cancellationToken);

        return abiertas
            .Where(convocatoria => convocatoria.FechaApertura <= ahora && ahora <= convocatoria.FechaCierre)
            .Select(convocatoria => convocatoria.ADto())
            .ToArray();
    }
}
