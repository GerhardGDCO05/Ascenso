using Ascenso.Auditoria.Domain.Reportes.ObjetosValor;

namespace Ascenso.Auditoria.Application.Reportes.Puertos;

/// <summary>
/// Puerto de lectura de los datos de partida del reporte de impacto (RF-33).
/// </summary>
public interface IImpactoDonanteLectura
{
    Task<DatosImpactoDonante> ObtenerDatosAsync(
        Guid donanteId,
        Guid? periodoAcademicoId,
        Guid? programaBecaId,
        CancellationToken cancellationToken = default);
}
