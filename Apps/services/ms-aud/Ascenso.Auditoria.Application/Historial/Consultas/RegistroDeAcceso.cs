using Ascenso.Auditoria.Domain.Historial.Agregados;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.Historial.Consultas;

/// <summary>
/// Guarda la constancia de una consulta administrativa en su propia transacción,
/// antes de devolver los datos (HU-28B: la consulta queda registrada).
/// </summary>
internal static class RegistroDeAcceso
{
    public static Task RegistrarAsync(
        IRegistroAccesoConsultaRepository accesos,
        IUnitOfWork unitOfWork,
        RegistroAccesoConsulta registro,
        CancellationToken cancellationToken)
        => unitOfWork.EjecutarEnTransaccionAsync(
            token => accesos.AgregarAsync(registro, token),
            cancellationToken);
}
