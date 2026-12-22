namespace Ascenso.Programas.Application.Auditoria.Abstracciones;

/// <summary>
/// Puerto de diagnóstico para registrar advertencias cuando no es posible emitir eventos hacia MS-AUD.
/// </summary>
public interface IAuditoriaIntegracionLogger
{
    void AdvertirPeriodoAcademicoNoEsGuid(
        Guid programaBecaId,
        Guid asignacionId,
        string periodoAcademicoId);
}
