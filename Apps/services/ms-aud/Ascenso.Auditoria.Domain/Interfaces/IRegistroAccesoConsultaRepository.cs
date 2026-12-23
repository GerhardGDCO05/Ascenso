using Ascenso.Auditoria.Domain.Historial.Agregados;

namespace Ascenso.Auditoria.Domain.Interfaces;

/// <summary>
/// Puerto de escritura de las constancias de consulta administrativa. Solo agrega.
/// </summary>
public interface IRegistroAccesoConsultaRepository
{
    Task AgregarAsync(RegistroAccesoConsulta registro, CancellationToken cancellationToken = default);
}
