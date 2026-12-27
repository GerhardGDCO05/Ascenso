namespace Ascenso.Programas.Application.Programas.Consultas.ObtenerMovimientoPresupuestoPorClave;

public sealed record ObtenerMovimientoPresupuestoPorClaveQuery(
    Guid ProgramaBecaId,
    string ClaveIdempotencia);
