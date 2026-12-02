using Ascenso.Postulaciones.Application.Convocatorias.DTOs;
using Ascenso.Postulaciones.Domain.Interfaces;

namespace Ascenso.Postulaciones.Application.Convocatorias.Consultas.ConsultarConvocatoriasAbiertas;

public sealed class ConsultarConvocatoriasAbiertasQueryHandler
{
    private readonly IConvocatoriasClient _convocatoriasClient;

    public ConsultarConvocatoriasAbiertasQueryHandler(IConvocatoriasClient convocatoriasClient)
    {
        _convocatoriasClient = convocatoriasClient ?? throw new ArgumentNullException(nameof(convocatoriasClient));
    }

    public async Task<IReadOnlyList<ConvocatoriaAbiertaDto>> HandleAsync(
        ConsultarConvocatoriasAbiertasQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var abiertas = await _convocatoriasClient.ConsultarAbiertasAsync(cancellationToken);
        return abiertas.Select(convocatoria => convocatoria.ADto()).ToArray();
    }
}
