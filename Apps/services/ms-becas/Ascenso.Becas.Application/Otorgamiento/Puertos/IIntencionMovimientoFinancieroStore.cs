using Ascenso.Becas.Application.Otorgamiento.Comandos.CicloVidaBeca;
using Ascenso.Becas.Application.Pausas.Comandos;
using Ascenso.Becas.Application.SeguimientoAcademico.Comandos.AplicarConsecuenciaPermanencia;
using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.Otorgamiento.Puertos;

/// <summary>Conserva la operación antes de llamar a MS-PRG, en una conexión independiente.</summary>
public interface IIntencionMovimientoFinancieroStore
{
    Task GuardarAsync(IntencionMovimientoFinanciero intencion,
        CancellationToken cancellationToken = default);

    Task<IntencionMovimientoFinanciero?> ObtenerAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<IntencionMovimientoFinanciero>> ObtenerPorBecaAsync(Guid becaId,
        CancellationToken cancellationToken = default);

    /// <summary>Detecta revocaciones académicas aún sin resolución contable.</summary>
    Task<bool> TieneRevocacionAcademicaPendienteAsync(Guid becaId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListarPendientesAsync(int limite, string? despuesDe = null,
        CancellationToken cancellationToken = default);

    Task MarcarOtpIntentadoAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);

    Task MarcarOtpConsumidoAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);

    Task GuardarReciboOtpAsync(string claveIdempotencia, ReciboConsumoOtp recibo,
        CancellationToken cancellationToken = default);

    Task EliminarAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);

    Task EliminarEnTransaccionAsync(string claveIdempotencia,
        CancellationToken cancellationToken = default);
}

/// <summary>Una única transición; nunca almacena el código OTP.</summary>
public sealed record IntencionMovimientoFinanciero(
    MovimientoPresupuestoPrograma Movimiento,
    SuspenderBecaCommand? Suspension,
    ReanudarBecaCommand? Reanudacion,
    ContextoOperacion Contexto,
    EvaluarPausaCommand? EvaluacionPausa = null,
    ReactivarPausaCommand? ReactivacionPausa = null,
    AplicarConsecuenciaPermanenciaCommand? ConsecuenciaAcademica = null,
    IntencionConfirmacionDesembolso? ConfirmacionDesembolso = null,
    IntencionRevocacionBeca? Revocacion = null,
    string? RolAutor = null,
    string? NombreAutor = null);

public sealed record IntencionConfirmacionDesembolso(
    Guid CalendarioId,
    int NumeroCuota,
    Guid AutorizacionOtpId,
    ContextoOperacion Contexto,
    bool OtpConsumido = false,
    bool OtpIntentado = false,
    string? HuellaPayloadOtp = null,
    string? HuellaVinculacion = null,
    string? ClaveIdempotencia = null,
    ReciboConsumoOtp? Recibo = null);

public sealed record IntencionRevocacionBeca(
    Guid BecaId,
    string Justificacion,
    Guid AutorizacionOtpId,
    ContextoOperacion Contexto,
    bool OtpConsumido = false,
    bool OtpIntentado = false,
    string? HuellaPayloadOtp = null,
    string? HuellaVinculacion = null,
    string? ClaveIdempotencia = null,
    ReciboConsumoOtp? Recibo = null);
