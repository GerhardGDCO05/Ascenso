namespace Ascenso.Programas.Application.Programas.DTOs;

public sealed record PoliticaCoberturaInternaDto(
    string Modalidad,
    decimal PorcentajeCobertura,
    decimal MontoFijoPeriodo,
    string Moneda);

public sealed record CondicionesPermanenciaInternaDto(
    decimal PromedioMinimoRenovacion,
    int MateriasMinimasAprobadas,
    int MaximoMateriasReprobadas,
    int HorasServicioPorPeriodo,
    string ConsecuenciaIncumplimiento);

public sealed record CostoMatriculaInternoDto(
    Guid CostoMatriculaReferenciaId,
    Guid CarreraId,
    Guid PeriodoAcademicoId,
    decimal MontoReferenciaMatricula,
    string Moneda,
    int NumeroVersion,
    DateOnly FechaVigenciaDesde,
    DateOnly? FechaVigenciaHasta,
    string Estado);

public sealed record ConvenioInternoDto(
    Guid UniversidadAliadaId,
    Guid ConvenioId,
    string Estado,
    DateOnly FechaFin);

public sealed record CondicionesProgramaInternoDto(
    Guid ProgramaBecaId,
    string Codigo,
    string Nombre,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool RequiereCompromisoFirmado,
    string Estado,
    Guid CarreraId,
    Guid PeriodoAcademicoId,
    Guid UniversidadAliadaId,
    PoliticaCoberturaInternaDto PoliticaCobertura,
    CondicionesPermanenciaInternaDto CondicionesPermanencia,
    CostoMatriculaInternoDto CostoMatricula,
    ConvenioInternoDto Convenio);

public sealed record DisponibilidadProgramaInternaDto(
    Guid ProgramaBecaId,
    string Moneda,
    decimal PresupuestoDisponible,
    decimal ComprometidoRenovacionesPendientes,
    int CuposDisponibles);

public sealed record ReservaPresupuestoInternaDto(
    Guid ReservaId,
    string Estado,
    decimal Monto,
    int Cupos,
    DateTimeOffset ExpiraEn,
    Guid? BecaId = null,
    Guid? BecaAnteriorId = null,
    Guid? ReservaAnteriorId = null,
    decimal? SaldoAnterior = null);

public sealed record MovimientoPresupuestoInternoAcuseDto(
    Guid MovimientoId,
    Guid ReferenciaId,
    string ClaveIdempotencia,
    string Estado,
    string? HuellaPayload = null,
    Guid? ReservaId = null);

public sealed record LiberacionCupoInternoAcuseDto(
    Guid LiberacionId,
    Guid ProgramaBecaId,
    Guid BecaId,
    Guid PeriodoAcademicoId,
    string ClaveIdempotencia,
    string Estado,
    Guid? ReservaId = null,
    decimal? MontoPendiente = null);

public sealed record CalendarioAcademicoInternoDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateOnly FechaLimiteReporteAcademico,
    bool Activo);

public sealed record CuotaPlanDesembolsoInternoDto(
    int NumeroCuota,
    DateOnly FechaProgramada,
    decimal Monto);

public sealed record PlanDesembolsoInternoDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Frecuencia,
    string Destinatario,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    IReadOnlyList<CuotaPlanDesembolsoInternoDto> Cuotas);

public sealed record CalendarioAcademicoConfiguradoDto(
    Guid Id,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateOnly FechaLimiteReporteAcademico,
    DateOnly? VentanaRenovacionInicio,
    DateOnly? VentanaRenovacionFin,
    bool Activo,
    Guid? PeriodoSiguienteId = null);

public sealed record PlanDesembolsoConfiguradoDto(
    Guid Id,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string Frecuencia,
    string Destinatario,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    bool Activo,
    IReadOnlyList<CuotaPlanDesembolsoInternoDto> Cuotas,
    Guid? CostoMatriculaReferenciaId = null,
    bool RequiereNuevaFirma = false,
    string? UrlPlantillaCompromiso = null);

public sealed record VentanaRenovacionInternaDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    DateOnly VentanaRenovacionInicio,
    DateOnly VentanaRenovacionFin,
    bool Activo,
    bool PermiteRenovacionTardiaExcepcional);

public sealed record VentanaRenovacionAnidadaDto(
    Guid PeriodoAcademicoId,
    DateOnly VentanaRenovacionInicio,
    DateOnly VentanaRenovacionFin,
    bool Activo,
    bool PermiteRenovacionTardiaExcepcional);

public sealed record PeriodoSiguienteRenovacionInternoDto(
    Guid ProgramaBecaId,
    Guid PeriodoOrigenId,
    Guid PeriodoSiguienteId,
    VentanaRenovacionAnidadaDto Ventana);

public sealed record CostoMatriculaRenovacionInternoDto(
    Guid CostoMatriculaReferenciaId,
    Guid PeriodoAcademicoId,
    decimal MontoReferenciaMatricula,
    string Moneda,
    int NumeroVersion,
    DateOnly FechaVigenciaDesde,
    DateOnly? FechaVigenciaHasta,
    string Estado);

public sealed record PlanRenovacionInternoDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    string NombrePrograma,
    bool PermiteAcumulacion,
    CostoMatriculaRenovacionInternoDto CostoMatricula,
    PoliticaCoberturaInternaDto PoliticaCobertura,
    CondicionesPermanenciaInternaDto CondicionesPermanencia,
    bool RequiereCompromisoFirmado,
    bool RequiereNuevaFirma,
    string? UrlPlantillaCompromiso,
    string Frecuencia,
    string Destinatario,
    DateOnly FechaInicio,
    DateOnly FechaFin,
    IReadOnlyList<CuotaPlanDesembolsoInternoDto> Cuotas);

public sealed record DisponibilidadRenovacionInternaDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    decimal MontoSolicitado,
    bool TieneDisponibilidad);

public sealed record PoliticaPausaInternaDto(
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId,
    int DuracionMaximaPausaPeriodos,
    string Estado);

public sealed record VinculoProgramaUniversidadInternoDto(
    Guid ProgramaBecaId,
    Guid UniversidadAliadaId,
    string ProgramaEstado,
    bool UniversidadActiva,
    bool TieneConvenioVigente,
    bool VinculadaAlPrograma,
    Guid? UsuarioEnlaceId);

public sealed record ResultadoOperacionInternaDto<T>(
    T Datos,
    bool EsReintento);
