namespace Ascenso.Becas.Application.Otorgamiento.Dtos;

/// <summary>
/// Resumen de lectura de una beca para la cartera paginada y el portal del becario.
/// </summary>
public sealed record BecaResumenDto(
    Guid BecaId,
    string CodigoBeca,
    Guid PostulanteEstudianteId,
    string NumeroDocumentoEstudiante,
    Guid PostulacionOrigenId,
    Guid ProgramaBecaId,
    string? NombrePrograma,
    Guid PeriodoVigenteActualId,
    int PeriodosCursados,
    int DuracionTotalPeriodos,
    string Estado,
    string CoberturaModalidad,
    decimal PorcentajeCobertura,
    decimal MontoComprometidoPeriodoActual,
    decimal MontoDesembolsadoPeriodoActual,
    bool RequiereCompromisoFirmado,
    bool CompromisoFirmadoAprobado,
    Guid? CompromisoId,
    string? EstadoCompromiso,
    bool HabilitadaParaDesembolso,
    DateOnly FechaOtorgamiento,
    DateOnly? FechaActivacion,
    DateOnly? FechaConclusionORevocacion);
