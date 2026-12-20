namespace Ascenso.Auditoria.Application.Historial.Consultas.ObtenerMiHistorial;

/// <summary>
/// Línea de tiempo del becario en sesión (HU-28A). El identificador sale siempre
/// del token, nunca de la URL, para que solo pueda ver su propio historial.
/// </summary>
public sealed record ObtenerMiHistorialQuery(
    Guid PostulanteEstudianteId,
    int Pagina = 1,
    int TamanoPagina = 50);
