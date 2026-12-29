namespace Ascenso.Auditoria.Domain.Auditoria.Enums;

/// <summary>
/// Tipo de decisión registrada en la bitácora de auditoría (HU-35A, DEC-03).
/// Se persiste como <c>varchar</c> en mayúsculas.
/// </summary>
public enum TipoAccionAuditoria
{
    Aprobacion = 1,
    Rechazo = 2,
    Otorgamiento = 3,
    Activacion = 4,
    Suspension = 5,
    Reanudacion = 6,
    Revocacion = 7,
    Renovacion = 8,
    CierreOferta = 9,
    Administracion = 10,
    SeguridadOtp = 11
}
