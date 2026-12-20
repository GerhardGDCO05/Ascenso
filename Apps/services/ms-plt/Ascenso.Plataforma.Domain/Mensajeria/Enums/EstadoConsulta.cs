namespace Ascenso.Plataforma.Domain.Mensajeria.Enums;

/// <summary>
/// Estado del ciclo de vida de una consulta de mensajería (DDD V7 Tabla 3.3 / RF-32).
/// </summary>
public enum EstadoConsulta
{
    Abierta = 1,
    Respondida = 2,
    Cerrada = 3
}
