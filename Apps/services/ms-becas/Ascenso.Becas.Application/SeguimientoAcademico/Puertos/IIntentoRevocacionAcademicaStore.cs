namespace Ascenso.Becas.Application.SeguimientoAcademico.Puertos;

/// <summary>
/// Registra el intento antes de consumir el OTP. Su presencia impide repetir una
/// revocación cuyo resultado externo puede ser indeterminado; no conserva códigos.
/// </summary>
public interface IIntentoRevocacionAcademicaStore
{
    Task<bool> ReservarAsync(Guid reporteId, Guid becaId,
        Guid autorizacionOtpId, Guid usuarioId,
        CancellationToken cancellationToken = default);

    Task LiberarTrasRechazoAsync(Guid reporteId, Guid autorizacionOtpId,
        CancellationToken cancellationToken = default);

    Task EliminarEnTransaccionAsync(Guid reporteId, Guid autorizacionOtpId,
        CancellationToken cancellationToken = default);
}
