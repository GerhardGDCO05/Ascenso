namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando una operación dejaría a la plataforma sin ningún usuario activo con rol DIRECCION.
/// </summary>
public sealed class UltimoDireccionActivoException : DomainException
{
    public const string CodigoError = "ULTIMO_DIRECCION_ACTIVO";

    public UltimoDireccionActivoException()
        : base(
            CodigoError,
            409,
            "No es posible desactivar ni retirar el rol DIRECCION al último usuario activo de Dirección.")
    {
    }
}
