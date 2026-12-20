using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;

namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

/// <summary>Conserva la operación antes de llamar a MS-PRG, en una conexión independiente.</summary>
public interface IIntencionMovimientoFinancieroStore
{
    Task GuardarAsync(IntencionMovimientoFinanciero intencion,
        CancellationToken cancellationToken = default);

    Task<IntencionMovimientoFinanciero?> ObtenerAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListarPendientesAsync(int limite, string? despuesDe = null,
        CancellationToken cancellationToken = default);

    Task EliminarEnTransaccionAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);
}

/// <summary>Una única transición sin OTP; no almacena secretos de autenticación.</summary>
public sealed record IntencionMovimientoFinanciero(
    MovimientoPresupuestoPrograma Movimiento,
    SuspenderBecaCommand? Suspension,
    ReanudarBecaCommand? Reanudacion,
    ContextoOperacion Contexto,
    EvaluarPausaCommand? EvaluacionPausa = null,
    ReactivarPausaCommand? ReactivacionPausa = null,
    AplicarConsecuenciaPermanenciaCommand? ConsecuenciaAcademica = null);
