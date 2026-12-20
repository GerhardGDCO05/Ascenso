namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando se asigna un rol con alcance acotado sin especificar al menos un programa válido.
/// </summary>
public sealed class AlcanceProgramaRequeridoException : DomainException
{
    public const string CodigoError = "ALCANCE_PROGRAMA_REQUERIDO";

    public AlcanceProgramaRequeridoException(string codigoRol)
        : base(
            CodigoError,
            400,
            $"El rol '{codigoRol}' requiere al menos un identificador de programa asignado en su alcance.")
    {
        CodigoRol = codigoRol;
    }

    public string CodigoRol { get; }
}
