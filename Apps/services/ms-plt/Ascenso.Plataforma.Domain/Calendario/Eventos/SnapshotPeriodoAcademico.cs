using Ascenso.Plataforma.Domain.Calendario.Enums;

namespace Ascenso.Plataforma.Domain.Calendario.Eventos;

/// <summary>
/// Fotografía inmutable del estado de un <c>PeriodoAcademico</c> para trazabilidad antes/después (RF-35 / RF-38).
/// </summary>
public sealed record class SnapshotPeriodoAcademico(
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    EstadoPeriodo Estado,
    bool EsActual);
