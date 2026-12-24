namespace Ascenso.Plataforma.Application.Comunicaciones.Interfaces;

/// <summary>
/// Datos mínimos de contacto de un usuario activo con rol <c>COORDINADOR_PROGRAMA</c>
/// asignado a un programa de becas.
/// </summary>
public sealed record CoordinadorProgramaDestinatario(
    Guid UsuarioDestinatarioId,
    string CorreoElectronico);

/// <summary>
/// Puerto saliente que resuelve los coordinadores activos (<c>COORDINADOR_PROGRAMA</c>)
/// asignados a un programa de becas específico.
/// </summary>
public interface IResolvedorCoordinadoresPrograma
{
    Task<IReadOnlyList<CoordinadorProgramaDestinatario>> ListarActivosPorProgramaAsync(
        Guid programaBecaId,
        CancellationToken ct = default);
}
