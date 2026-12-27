namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

public enum TipoMovimientoPresupuestoPrograma
{
    DesembolsoConfirmado = 1,
    Suspension = 2,
    Reanudacion = 3,
    Revocacion = 4
}

public sealed record MovimientoPresupuestoPrograma(
    Guid ProgramaBecaId, Guid BecaId, Guid PeriodoAcademicoId,
    Guid ReferenciaId, TipoMovimientoPresupuestoPrograma Tipo,
    decimal Monto, string ClaveIdempotencia);

public sealed record ResultadoMovimientoPresupuesto(
    Guid MovimientoId,
    Guid ReferenciaId,
    string ClaveIdempotencia,
    string Estado,
    string? HuellaPayload = null);

/// <summary>Movimiento contable síncrono que debe confirmarse antes del commit local.</summary>
public interface IMovimientoPresupuestoPrograma
{
    Task AsegurarDisponibleAsync(CancellationToken cancellationToken = default);

    Task RegistrarAsync(MovimientoPresupuestoPrograma movimiento,
        CancellationToken cancellationToken = default);

    /// <summary>Consulta un ACK previamente aceptado para recuperar una respuesta perdida.</summary>
    Task<ResultadoMovimientoPresupuesto?> ConsultarAsync(Guid programaBecaId,
        string claveIdempotencia, CancellationToken cancellationToken = default);
}
