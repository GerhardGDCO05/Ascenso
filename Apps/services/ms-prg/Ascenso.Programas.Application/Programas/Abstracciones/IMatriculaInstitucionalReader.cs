namespace Ascenso.Programas.Application.Programas.Abstracciones;

/// <summary>Resuelve la carrera de una versión de matrícula sin seleccionar otra por defecto.</summary>
public interface IMatriculaInstitucionalReader
{
    Task<Guid?> ObtenerCarreraAsync(Guid costoMatriculaReferenciaId, CancellationToken cancellationToken);
}
