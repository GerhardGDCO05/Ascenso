namespace Ascenso.Becas.Domain.Ports;

public interface IPeriodosAcademicosClient
{
    Task<ResultadoPeriodoAcademico> ObtenerPorIdAsync(Guid periodoId,
        CancellationToken cancellationToken = default);

    Task<ResultadoPeriodoAcademico> ObtenerActualAsync(
        CancellationToken cancellationToken = default);
}
