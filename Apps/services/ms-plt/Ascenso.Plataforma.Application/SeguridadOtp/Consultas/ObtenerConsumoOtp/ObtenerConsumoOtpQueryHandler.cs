using Ascenso.Plataforma.Application.SeguridadOtp.DTOs;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Domain.SeguridadOtp.Agregados;
using Ascenso.Plataforma.Domain.SeguridadOtp.Enums;

namespace Ascenso.Plataforma.Application.SeguridadOtp.Consultas.ObtenerConsumoOtp;

/// <summary>
/// Resuelve el estado de conciliación de un consumo OTP buscando primero por <c>clave_idempotencia</c>
/// exacto y luego por el respaldo canónico <c>otp-{guid}</c> emitido por <c>OtpClient</c>.
/// </summary>
public sealed class ObtenerConsumoOtpQueryHandler
{
    public const string EstadoConsumido = "CONSUMIDO";
    public const string EstadoPendiente = "PENDIENTE";
    public const string EstadoExpirado = "EXPIRADO";
    public const string EstadoBloqueado = "BLOQUEADO";

    private const string PrefijoClaveCanonica = "otp-";

    private readonly IAutorizacionOtpRepository _otpRepository;
    private readonly TimeProvider _timeProvider;

    public ObtenerConsumoOtpQueryHandler(
        IAutorizacionOtpRepository otpRepository,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(otpRepository);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _otpRepository = otpRepository;
        _timeProvider = timeProvider;
    }

    public async Task<EstadoConsumoOtpResponse> EjecutarAsync(
        ObtenerConsumoOtpQuery query,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (string.IsNullOrWhiteSpace(query.ClaveIdempotencia))
        {
            throw new ArgumentException("La clave de idempotencia es obligatoria.", nameof(query));
        }

        var claveNormalizada = query.ClaveIdempotencia.Trim();
        if (claveNormalizada.Length > AutorizacionOTP.LongitudMaximaClaveIdempotencia)
        {
            throw new ArgumentException(
                $"La clave de idempotencia no puede superar {AutorizacionOTP.LongitudMaximaClaveIdempotencia} caracteres.",
                nameof(query));
        }

        var autorizacion = await _otpRepository.ObtenerPorClaveIdempotenciaAsync(claveNormalizada, ct);
        if (autorizacion is null && IntentarExtraerIdDesdeClaveCanonica(claveNormalizada, out var autorizacionId))
        {
            autorizacion = await _otpRepository.ObtenerPorIdSoloLecturaAsync(autorizacionId, ct);
        }

        if (autorizacion is null)
        {
            throw new OtpConsumoNoEncontradoException();
        }

        var ahoraUtc = _timeProvider.GetUtcNow();
        var estadoSalida = autorizacion.Estado switch
        {
            EstadoOtp.Consumida => EstadoConsumido,
            EstadoOtp.Bloqueada => EstadoBloqueado,
            EstadoOtp.Expirada => EstadoExpirado,
            EstadoOtp.Pendiente => autorizacion.EstaExpirada(ahoraUtc) ? EstadoExpirado : EstadoPendiente,
            _ => throw new InvalidOperationException($"Estado OTP no soportado: {autorizacion.Estado}.")
        };

        var claveRespuesta = autorizacion.ClaveIdempotencia ?? claveNormalizada;

        return new EstadoConsumoOtpResponse(
            estadoSalida,
            autorizacion.ReciboConsumoId,
            autorizacion.Id,
            claveRespuesta,
            autorizacion.HuellaVinculacion,
            autorizacion.FechaConsumo);
    }

    private static bool IntentarExtraerIdDesdeClaveCanonica(string claveIdempotencia, out Guid autorizacionOtpId)
    {
        if (!claveIdempotencia.StartsWith(PrefijoClaveCanonica, StringComparison.OrdinalIgnoreCase))
        {
            autorizacionOtpId = Guid.Empty;
            return false;
        }

        var sufijo = claveIdempotencia[PrefijoClaveCanonica.Length..];
        if (Guid.TryParse(sufijo, out var parsed) && parsed != Guid.Empty)
        {
            autorizacionOtpId = parsed;
            return true;
        }

        autorizacionOtpId = Guid.Empty;
        return false;
    }
}
