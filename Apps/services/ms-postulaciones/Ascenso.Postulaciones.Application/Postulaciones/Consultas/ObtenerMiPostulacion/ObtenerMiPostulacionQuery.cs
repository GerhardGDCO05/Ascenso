namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerMiPostulacion;

public sealed record ObtenerMiPostulacionQuery(
    Guid PostulacionId,
    bool PermitirAccesoAdministrativo = false,
    bool EsAccesoGlobal = false,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
