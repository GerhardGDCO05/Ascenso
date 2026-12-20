namespace Ascenso.Postulaciones.Domain.Enums;

/// <summary>
/// Resultado de la compuerta de verificación automática de elegibilidad (RF-04 / DEC-09)
/// previo a la revisión documental manual (RF-03).
/// </summary>
public enum EstadoElegibilidadAutomatica
{
    Pendiente,
    Aprobada,
    AnuladaPorExcepcion,
    Rechazada
}
