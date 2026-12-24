namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ObtenerVerificacionElegibilidad;

public sealed record class ObtenerVerificacionElegibilidadQuery(
    Guid PostulacionId,
    bool PermitirAccesoAdministrativo = false,
    bool PuedeEvaluarAnulacion = false,
    bool EsAccesoGlobal = true,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
