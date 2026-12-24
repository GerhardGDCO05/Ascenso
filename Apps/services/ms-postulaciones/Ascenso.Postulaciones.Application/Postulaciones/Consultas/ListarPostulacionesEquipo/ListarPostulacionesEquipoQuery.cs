namespace Ascenso.Postulaciones.Application.Postulaciones.Consultas.ListarPostulacionesEquipo;

public sealed record ListarPostulacionesEquipoQuery(
    Guid? ConvocatoriaId = null,
    string? Estado = null,
    string? Busqueda = null,
    int Pagina = 1,
    int TamanioPagina = 20,
    bool EsAccesoGlobal = false,
    IReadOnlyCollection<Guid>? ProgramasAutorizados = null);
