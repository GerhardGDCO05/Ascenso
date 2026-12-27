namespace Ascenso.Becas.Domain.Ports;

/// <summary>
/// Resultado del consumo de un código OTP.
/// </summary>
public sealed record ResultadoConsumoOtp(
    bool Consumido,
    string? CodigoError = null,
    Guid? ReciboConsumoId = null,
    Guid? AutorizacionOtpId = null,
    string? ClaveIdempotencia = null,
    string? HuellaVinculacion = null,
    DateTimeOffset? FechaConsumoUtc = null)
{
    public ReciboConsumoOtp? Recibo => Consumido
        && ReciboConsumoId is { } recibo && recibo != Guid.Empty
        && AutorizacionOtpId is { } autorizacion && autorizacion != Guid.Empty
        && !string.IsNullOrWhiteSpace(ClaveIdempotencia)
        && !string.IsNullOrWhiteSpace(HuellaVinculacion)
        && FechaConsumoUtc is { } fecha
        ? new ReciboConsumoOtp(recibo, autorizacion, ClaveIdempotencia,
            HuellaVinculacion, fecha)
        : null;
}

public sealed record ReciboConsumoOtp(
    Guid ReciboConsumoId,
    Guid AutorizacionOtpId,
    string ClaveIdempotencia,
    string HuellaVinculacion,
    DateTimeOffset FechaConsumoUtc);

public enum EstadoConciliacionOtp
{
    Consumido,
    Pendiente,
    Expirado,
    Bloqueado,
    NoEncontrado
}

public sealed record ResultadoConsultaConsumoOtp(
    EstadoConciliacionOtp Estado,
    Guid? ReciboConsumoId = null,
    Guid? AutorizacionOtpId = null,
    string? ClaveIdempotencia = null,
    string? HuellaVinculacion = null,
    DateTimeOffset? FechaConsumoUtc = null)
{
    public bool ConsumoConfirmado => Estado == EstadoConciliacionOtp.Consumido
        && ReciboConsumoId is { } recibo && recibo != Guid.Empty
        && AutorizacionOtpId is { } autorizacion && autorizacion != Guid.Empty
        && !string.IsNullOrWhiteSpace(ClaveIdempotencia)
        && !string.IsNullOrWhiteSpace(HuellaVinculacion)
        && FechaConsumoUtc is not null;

    public ReciboConsumoOtp? Recibo => ConsumoConfirmado
        ? new ReciboConsumoOtp(ReciboConsumoId!.Value, AutorizacionOtpId!.Value,
            ClaveIdempotencia!, HuellaVinculacion!, FechaConsumoUtc!.Value)
        : null;
}
