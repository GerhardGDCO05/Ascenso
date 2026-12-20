using Ascenso.Plataforma.Domain.Calendario.Agregados;
using Ascenso.Plataforma.Domain.Calendario.Enums;

namespace Ascenso.Plataforma.Application.Calendario.DTOs;

/// <summary>
/// Representación administrativa completa de un periodo académico en la API pública (RF-38).
/// </summary>
public sealed record class PeriodoAcademicoDto(
    Guid Id,
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    string Estado,
    bool EsActual,
    string? MotivoUltimaExtension,
    int Version,
    DateTimeOffset FechaCreacionUtc,
    DateTimeOffset FechaUltimaModificacionUtc);

/// <summary>
/// Contrato interno de lectura compatible simultáneamente con MS-PRG, MS-POS y MS-BEC
/// (docs/est_ndar_de_permisos_y_realm.md §6).
/// </summary>
public sealed record class PeriodoAcademicoInternoDto(
    Guid Id,
    Guid PeriodoAcademicoId,
    string Codigo,
    string Nombre,
    int OrdenSecuencia,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    string Estado,
    bool EsActual);

/// <summary>
/// Estado preventivo de activación del siguiente periodo académico (RF-38 / HU 38.2).
/// </summary>
public sealed record class EstadoActivacionCalendarioDto(
    PeriodoAcademicoDto? PeriodoVigenteActual,
    PeriodoAcademicoDto? SiguientePeriodoProgramado,
    bool RequiereAlertaPreventiva,
    int DiasTranscurridosDesdeFechaInicio,
    DateOnly FechaReferenciaServidor);

/// <summary>
/// Resultado de la activación manual atómica del nuevo periodo académico vigente (RF-38 / HU 38.2 / C7).
/// </summary>
public sealed record class ResultadoActivacionPeriodoDto(
    PeriodoAcademicoDto PeriodoActivado,
    PeriodoAcademicoDto? PeriodoFinalizado);

public static class PeriodoAcademicoMapeador
{
    public static PeriodoAcademicoDto ADto(PeriodoAcademico periodo)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        return new PeriodoAcademicoDto(
            periodo.Id,
            periodo.Codigo,
            periodo.Nombre,
            periodo.OrdenSecuencia,
            periodo.FechaInicio,
            periodo.FechaFin,
            periodo.Estado.ACodigo(),
            periodo.EsActual,
            periodo.MotivoUltimaExtension,
            periodo.Version,
            periodo.FechaCreacion,
            periodo.FechaUltimaModificacion);
    }

    public static PeriodoAcademicoInternoDto AInternoDto(PeriodoAcademico periodo)
    {
        ArgumentNullException.ThrowIfNull(periodo);

        return new PeriodoAcademicoInternoDto(
            periodo.Id,
            periodo.Id,
            periodo.Codigo,
            periodo.Nombre,
            periodo.OrdenSecuencia,
            periodo.FechaInicio,
            periodo.FechaFin,
            periodo.Estado.ACodigo(),
            periodo.EsActual);
    }
}
