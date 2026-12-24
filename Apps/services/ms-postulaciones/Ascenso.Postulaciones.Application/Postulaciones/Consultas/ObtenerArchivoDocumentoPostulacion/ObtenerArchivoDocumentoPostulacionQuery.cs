namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerArchivoDocumentoPostulacion;

public sealed record ObtenerArchivoDocumentoPostulacionQuery(
    Guid PostulacionId,
    Guid DocumentoRequeridoId,
    int? Version = null,
    bool PermitirAccesoAdministrativo = false,
    bool EsAccesoGlobal = false,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
