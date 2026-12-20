namespace Ascenso.Postulaciones.Domain.Enums;

/// <summary>
/// Los 7 estados oficiales del ciclo de vida de una postulación según el PRD y DDD V7.
/// </summary>
public enum EstadoPostulacion
{
    Recibida,
    EnVerificacion,
    EnEvaluacion,
    NoElegible,
    Otorgada,
    Rechazada,
    Retirada
}
