namespace Ascenso.Plataforma.Domain.Interfaces;

/// <summary>
/// Puerto saliente para consultar si un periodo académico PROGRAMADO posee registros asociados
/// en otros microservicios antes de permitir su eliminación física (RF-38).
/// </summary>
public interface IVerificadorUsoPeriodoAcademico
{
    Task<bool> TieneRegistrosAsociadosAsync(Guid periodoAcademicoId, CancellationToken ct = default);
}
