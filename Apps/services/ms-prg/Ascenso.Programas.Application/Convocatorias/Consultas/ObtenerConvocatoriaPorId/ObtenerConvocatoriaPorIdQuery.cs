namespace Ascenso.Programas.Application.Convocatorias.Consultas.ObtenerConvocatoriaPorId;

public sealed record ObtenerConvocatoriaPorIdQuery(
    Guid ConvocatoriaId,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
