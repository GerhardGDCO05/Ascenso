using Ascenso.Becas.Domain.Pausas.Agregados;

namespace Ascenso.Becas.Domain.Ports;

public interface IPausaAplazamientoRepository
{
    Task<PausaAplazamiento?> ObtenerParaConsultaAsync(Guid pausaId,
        CancellationToken cancellationToken = default);

    Task<PausaAplazamiento?> ObtenerParaActualizarAsync(Guid pausaId,
        CancellationToken cancellationToken = default);

    Task<bool> ExisteAbiertaPorBecaAsync(Guid becaId,
        CancellationToken cancellationToken = default);

    Task AgregarAsync(PausaAplazamiento pausa,
        CancellationToken cancellationToken = default);
}
