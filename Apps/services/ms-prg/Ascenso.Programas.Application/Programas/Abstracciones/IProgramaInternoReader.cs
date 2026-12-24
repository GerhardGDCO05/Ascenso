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

/// <summary>
/// Puerto de lectura optimizada para los contratos internos de programas.
/// </summary>
public interface IProgramaInternoReader
{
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
}
