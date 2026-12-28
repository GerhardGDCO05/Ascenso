using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;

namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto de persistencia para el agregado raíz <see cref="PeriodoAcademico"/> (RF-38).
/// </summary>
public interface IPeriodoAcademicoRepository
{
    Task<PeriodoAcademico?> ObtenerPorIdAsync(Guid periodoAcademicoId, CancellationToken ct = default);

    Task<PeriodoAcademico?> ObtenerPorIdSoloLecturaAsync(Guid periodoAcademicoId, CancellationToken ct = default);

    Task<PeriodoAcademico?> ObtenerActualAsync(CancellationToken ct = default);

    Task<IReadOnlyList<PeriodoAcademico>> ListarAsync(EstadoPeriodo? estado = null, CancellationToken ct = default);

    Task<bool> ExisteCodigoAsync(
        string codigoNormalizado,
        Guid? excluirId = null,
        CancellationToken ct = default);

    Task<bool> ExisteOrdenSecuenciaAsync(
        int ordenSecuencia,
        Guid? excluirId = null,
        CancellationToken ct = default);

    Task AgregarAsync(PeriodoAcademico periodo, CancellationToken ct = default);

    void Eliminar(PeriodoAcademico periodo);
}
