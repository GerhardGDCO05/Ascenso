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

    /// <summary>
    /// Registra el atributo <c>postulante_id</c> en el usuario de identidad para que su token lo incluya
    /// (MS-BEC autoriza con ese claim y MS-PLT lo usa para asignar el rol <c>BECARIO</c>).
    /// Es idempotente y nunca sobrescribe un <c>postulante_id</c> distinto ya registrado.
    /// </summary>
    Task<ResultadoVinculacionPostulante> VincularPostulanteIdAsync(
        Guid usuarioId,
        Guid postulanteId,
        CancellationToken ct = default);
}

/// <summary>Resultado de registrar el atributo <c>postulante_id</c> en el proveedor de identidad.</summary>
public enum ResultadoVinculacionPostulante
{
    Vinculado = 1,
    YaVinculado = 2,
    VinculadoAOtroPostulante = 3,
    UsuarioNoEncontrado = 4,
    SinProveedorIdentidad = 5
}
