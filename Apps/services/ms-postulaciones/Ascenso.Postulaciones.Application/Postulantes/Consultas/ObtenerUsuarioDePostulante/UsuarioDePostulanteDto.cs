namespace Ascenso.Postulaciones.Application.Postulantes.Consultas.ObtenerUsuarioDePostulante;

/// <summary>
/// Vínculo entre el expediente del postulante y su usuario de identidad (sujeto <c>sub</c>).
/// </summary>
public sealed record UsuarioDePostulanteDto(
    Guid PostulanteId,
    Guid UsuarioId);
