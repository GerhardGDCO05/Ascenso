namespace Ascenso.Becas.Application.Otorgamiento.Dtos;

/// <summary>Información para subsanar la suspensión, solo en el detalle autorizado de la beca.</summary>
public sealed record SuspensionVigenteDto(
    Guid SuspensionId,
    string MotivoSuspension,
    string RequisitosParaReanudar,
    DateOnly FechaInicio,
    DateOnly? FechaRevisionProgramada,
    bool EsIndefinida,
    string TipoSuspension);
