using Ascenso.Becas.Domain.Otorgamiento.ValueObjects;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Application.SeguimientoAcademico.Puertos;

/// <summary>
/// Registra el intento antes de consumir el OTP. Su presencia impide repetir una
/// revocación cuyo resultado externo puede ser indeterminado; no conserva códigos.
/// </summary>
public interface IIntentoRevocacionAcademicaStore
{
    Task<bool> ReservarAsync(Guid reporteId, Guid becaId,
        Guid autorizacionOtpId, Guid usuarioId, string huellaPayloadOtp,
        string huellaVinculacionOtp, ContextoOperacion contexto,
        CancellationToken cancellationToken = default);

    Task<IntentoRevocacionAcademica?> ObtenerAsync(Guid reporteId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> ListarPendientesAsync(int limite,
        Guid? despuesDe = null, CancellationToken cancellationToken = default);

    Task MarcarOtpIntentadoAsync(Guid reporteId,
        CancellationToken cancellationToken = default);

    Task ActualizarVinculacionOtpAsync(Guid reporteId, string huellaPayloadOtp,
        string huellaVinculacionOtp, CancellationToken cancellationToken = default);

    Task GuardarReciboOtpAsync(Guid reporteId, ReciboConsumoOtp recibo,
        CancellationToken cancellationToken = default);

    Task LiberarTrasRechazoAsync(Guid reporteId, Guid autorizacionOtpId,
        CancellationToken cancellationToken = default);

    Task EliminarEnTransaccionAsync(Guid reporteId, Guid autorizacionOtpId,
        CancellationToken cancellationToken = default);
}

public sealed record IntentoRevocacionAcademica(
    Guid ReporteId,
    Guid BecaId,
    Guid AutorizacionOtpId,
    Guid UsuarioId,
    string HuellaPayloadOtp,
    string HuellaVinculacionOtp,
    string ClaveIdempotencia,
    Guid CorrelacionId,
    DateTimeOffset FechaOperacion,
    bool OtpIntentado,
    ReciboConsumoOtp? Recibo);
