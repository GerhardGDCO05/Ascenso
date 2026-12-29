using Ascenso.Programas.Domain.Programas.Agregados;
using Ascenso.Programas.Domain.Programas.Entidades;
using Ascenso.Programas.Domain.Universidades.Agregados;
using Ascenso.Programas.Domain.Universidades.Entidades;

namespace Ascenso.Programas.Application.Programas.Abstracciones;

public sealed record DatosCondicionesProgramaInterno(
    ProgramaBeca Programa,
    UniversidadAliada? Universidad,
    CarreraElegible? Carrera,
    CostoMatriculaReferencia? CostoMatriculaVigente);

public sealed record DatosDisponibilidadProgramaInterna(
    ProgramaBeca Programa,
    decimal ComprometidoRenovacionesPendientes);

public sealed record DatosCalendarioAcademicoInterno(
    ProgramaBeca Programa,
    CalendarioAcademicoPrograma? Calendario);

public sealed record DatosPlanDesembolsosInterno(
    ProgramaBeca Programa,
    PlanDesembolsoPrograma? Plan);

public sealed record DatosPeriodoSiguienteRenovacionInterno(
    ProgramaBeca Programa,
    CalendarioAcademicoPrograma? CalendarioOrigen,
    CalendarioAcademicoPrograma? CalendarioSiguiente);

public sealed record DatosPlanRenovacionInterno(
    ProgramaBeca Programa,
    PlanDesembolsoPrograma? Plan,
    CostoMatriculaReferencia? CostoMatriculaVigente);

public sealed record DatosVinculoProgramaUniversidadInterno(
    ProgramaBeca Programa,
    UniversidadAliada? Universidad);

/// <summary>
/// Puerto de lectura optimizada para los contratos internos de programas.
/// </summary>
public interface IProgramaInternoReader
{
    Task<bool> PeriodoEnUsoAsync(Guid periodoId, string codigo, CancellationToken ct);

    Task<ProgramaBeca?> ObtenerProgramaPorIdAsync(
        Guid programaBecaId,
        CancellationToken cancellationToken = default);

    Task<DatosCondicionesProgramaInterno?> ObtenerDatosCondicionesAsync(
        Guid programaBecaId,
        Guid carreraId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    Task<DatosDisponibilidadProgramaInterna?> ObtenerDatosDisponibilidadAsync(
        Guid programaBecaId,
        CancellationToken cancellationToken = default);

    Task<DatosCalendarioAcademicoInterno?> ObtenerDatosCalendarioAcademicoAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    Task<DatosPlanDesembolsosInterno?> ObtenerDatosPlanDesembolsosAsync(
        Guid programaBecaId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default);

    Task<DatosPeriodoSiguienteRenovacionInterno?> ObtenerDatosPeriodoSiguienteRenovacionAsync(
        Guid programaBecaId,
        Guid periodoOrigenId,
        CancellationToken cancellationToken = default);

    Task<DatosPlanRenovacionInterno?> ObtenerDatosPlanRenovacionAsync(
        Guid programaBecaId,
        Guid periodoSolicitadoId,
        CancellationToken cancellationToken = default);

    Task<DatosVinculoProgramaUniversidadInterno?> ObtenerDatosVinculoUniversidadAsync(
        Guid programaBecaId,
        Guid universidadAliadaId,
        CancellationToken cancellationToken = default);

    Task<bool> ExisteMovimientoEnProgramaAsync(
        Guid programaBecaId,
        Guid movimientoId,
        CancellationToken cancellationToken = default);
}
