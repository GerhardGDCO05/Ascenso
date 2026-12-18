namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// Se lanza cuando los días de anticipación configurados incumplen las reglas de negocio (1–30, no vacíos y sin duplicados).
/// </summary>
public sealed class DiasAnticipacionInvalidosException : DomainException
{
    public const string CodigoError = "DIAS_ANTICIPACION_INVALIDOS";

    public DiasAnticipacionInvalidosException(string mensaje)
        : base(CodigoError, 400, mensaje)
    {
    }
}
