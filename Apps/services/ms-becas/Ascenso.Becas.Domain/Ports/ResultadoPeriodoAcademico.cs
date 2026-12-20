namespace Ascenso.Becas.Domain.Ports;

public sealed record ResultadoPeriodoAcademico(
    Guid PeriodoAcademicoId,
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    string Estado,
    bool EsActual)
{
    /// <summary>
    /// Valida el estado oficial <c>VIGENTE</c> emitido por MS-PLT (estándar §6)
    /// conservando compatibilidad con fixtures previos que usen <c>ACTIVO</c>.
    /// </summary>
    public static bool EsEstadoVigente(string? estado) =>
        string.Equals(estado, "VIGENTE", StringComparison.OrdinalIgnoreCase)
        || string.Equals(estado, "ACTIVO", StringComparison.OrdinalIgnoreCase);
}
