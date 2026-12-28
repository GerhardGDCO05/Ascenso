namespace Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

/// <summary>
/// Usuario de identidad (sujeto <c>sub</c>) titular de un expediente de postulante o becario.
/// </summary>
public sealed record UsuarioPostulanteResuelto(
    Guid UsuarioId,
    string? CorreoElectronico,
    bool Activo);

/// <summary>
/// Puerto saliente que resuelve el usuario de identidad de un postulante o becario externo
/// (RF-29 / RF-30). Devuelve <see langword="null"/> si el proveedor de identidad no lo conoce.
/// </summary>
public interface IResolvedorUsuarioPostulante
{
    /// <summary>Busca el usuario cuyo atributo <c>postulante_id</c> coincide con el indicado.</summary>
    Task<UsuarioPostulanteResuelto?> ResolverPorPostulanteIdAsync(
        Guid postulanteId,
        CancellationToken ct = default);

    /// <summary>Busca el usuario por su sujeto de identidad (<c>sub</c>).</summary>
    Task<UsuarioPostulanteResuelto?> ResolverPorUsuarioIdAsync(
        Guid usuarioId,
        CancellationToken ct = default);
}
