using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.Mensajeria.Enums;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Referencias;

/// <summary>
/// Adaptador nulo utilizado cuando la validación síncrona contra <c>MS-POS</c>/<c>MS-BEC</c> está deshabilitada.
/// </summary>
internal sealed class VerificadorTitularidadReferenciaSinOperacion : IVerificadorTitularidadReferenciaClient
{
    public Task<ResultadoVerificacionTitularidad> VerificarTitularidadAsync(
        TipoReferenciaConsulta tipoReferencia,
        Guid referenciaId,
        Guid usuarioId,
        Guid? postulanteId,
        CancellationToken ct = default)
        => Task.FromResult(new ResultadoVerificacionTitularidad(Existe: true, EsTitular: true, ProgramaId: Guid.Empty));
}
