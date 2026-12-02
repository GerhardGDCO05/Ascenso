namespace Ascenso.Postulaciones.Application.Rubricas.Comandos.ClonarRubrica;

public sealed record class ClonarRubricaCommand(
    Guid RubricaOrigenId,
    Guid ConvocatoriaDestinoId,
    Guid? ProgramaBecaDestinoId = null,
    string? Nombre = null);
