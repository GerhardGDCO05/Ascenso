namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.VerificarTitularidadPostulacion;

public sealed record VerificarTitularidadPostulacionQuery(
    Guid PostulacionId,
    Guid UsuarioId,
    Guid? PostulanteId = null);
