namespace Ascenso.Programas.Application.Convocatorias.Consultas.ConsultarDocumentosRequeridos;

public sealed record ConsultarDocumentosRequeridosQuery(
    Guid ConvocatoriaId,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
