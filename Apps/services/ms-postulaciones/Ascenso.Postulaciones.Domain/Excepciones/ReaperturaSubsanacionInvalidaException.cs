namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando una solicitud de reapertura excepcional de subsanación incumple
/// el estado/causa requerida, la justificación mínima o la nueva fecha límite futura (DEC-09).
/// </summary>
public sealed class ReaperturaSubsanacionInvalidaException : DomainException
{
    public const string CodigoError = "REAPERTURA_SUBSANACION_INVALIDA";

    public ReaperturaSubsanacionInvalidaException(string? mensaje = null, int estadoHttp = 409)
        : base(
            CodigoError,
            estadoHttp,
            string.IsNullOrWhiteSpace(mensaje)
                ? "No es posible reabrir la subsanación documental para esta postulación."
                : mensaje)
    {
    }
}
