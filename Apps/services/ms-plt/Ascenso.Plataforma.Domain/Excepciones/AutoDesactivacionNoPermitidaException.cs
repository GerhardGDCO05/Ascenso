namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando un administrador intenta desactivar su propia cuenta.
/// </summary>
public sealed class AutoDesactivacionNoPermitidaException : DomainException
{
    public const string CodigoError = "AUTO_DESACTIVACION_NO_PERMITIDA";

    public AutoDesactivacionNoPermitidaException()
        : base(
            CodigoError,
            409,
            "Un administrador no puede desactivar su propia cuenta.")
    {
    }
}
