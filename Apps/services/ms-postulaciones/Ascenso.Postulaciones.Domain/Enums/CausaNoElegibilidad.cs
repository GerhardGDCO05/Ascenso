namespace Ascenso.Postulaciones.Domain.Enums;

/// <summary>
/// Causa exacta por la cual una postulación transicionó a estado <see cref="EstadoPostulacion.NoElegible"/> (DEC-09).
/// </summary>
public enum CausaNoElegibilidad
{
    ReglaElegibilidad,
    DocumentacionNoSubsanada
}
