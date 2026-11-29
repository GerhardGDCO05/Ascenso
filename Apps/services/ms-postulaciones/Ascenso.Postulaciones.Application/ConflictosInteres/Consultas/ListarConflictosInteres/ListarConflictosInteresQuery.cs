using Ascenso.Postulaciones.Domain.Enums;

namespace Ascenso.Postulaciones.Application.ConflictosInteres.Consultas.ListarConflictosInteres;

public sealed record class ListarConflictosInteresQuery(
    Guid? ConvocatoriaId = null,
    EstadoSeguimientoConflictoInteres? EstadoSeguimiento = null,
    int Pagina = 1,
    int Tamano = 20);
