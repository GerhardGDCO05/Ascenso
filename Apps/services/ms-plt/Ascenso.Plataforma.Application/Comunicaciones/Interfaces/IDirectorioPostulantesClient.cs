namespace Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

/// <summary>
/// Puerto saliente hacia <c>MS-POS</c>, dueño de los expedientes: devuelve el usuario de identidad
/// (sujeto <c>sub</c>) de un postulante cuando Keycloak aún no tiene su atributo <c>postulante_id</c>
/// (RF-29 / RF-30). Devuelve <see langword="null"/> si el expediente no existe o la integración está apagada.
/// </summary>
public interface IDirectorioPostulantesClient
{
    Task<Guid?> ObtenerUsuarioIdAsync(Guid postulanteId, CancellationToken ct = default);
}
