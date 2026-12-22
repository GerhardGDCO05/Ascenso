namespace Ascenso.Auditoria.Application.Historial.Puertos;

/// <summary>
/// Claves de una beca tomadas de su último hecho en el historial.
/// </summary>
public sealed record ContextoBecaHistorial(
    Guid PostulanteEstudianteId,
    Guid CadenaBecaId,
    Guid ProgramaBecaId,
    Guid PeriodoAcademicoId);

/// <summary>
/// Resuelve las claves de una beca a partir de los hechos ya proyectados. Lo usan los hitos
/// de MS-BEC que solo informan <c>becaId</c> (docs/contratos/ms-bec/eventos.md).
/// </summary>
public interface IContextoBecaHistorial
{
    Task<ContextoBecaHistorial?> ObtenerAsync(Guid becaId, CancellationToken cancellationToken = default);
}
