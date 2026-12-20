using Ascenso.Plataforma.Domain.Interfaces;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Calendario;

/// <summary>
/// Adaptador por defecto mientras MS-PRG y MS-BEC exponen consultas de uso por periodo académico.
/// Los periodos VIGENTE y FINALIZADO siempre quedan protegidos en el dominio.
/// </summary>
internal sealed class VerificadorUsoPeriodoAcademicoSinOperacion : IVerificadorUsoPeriodoAcademico
{
    public Task<bool> TieneRegistrosAsociadosAsync(Guid periodoAcademicoId, CancellationToken ct = default)
        => Task.FromResult(false);
}
