namespace Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

/// <summary>
/// Datos mínimos de contacto y estado de un evaluador resuelto a partir de su identificador (<c>sub</c> o <c>Id</c>).
/// </summary>
public sealed record DestinatarioCorreo(
    Guid UsuarioId,
    string CorreoElectronico,
    bool Activo);

/// <summary>
/// Puerto saliente que resuelve el correo electrónico y estado activo de un evaluador.
/// </summary>
public interface IResolvedorDestinatarioCorreo
{
    Task<DestinatarioCorreo?> ResolverPorUsuarioIdAsync(
        Guid usuarioId,
        CancellationToken ct = default);
}
