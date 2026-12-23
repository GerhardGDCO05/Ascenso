namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando una postulación en estado <c>EN_EVALUACION</c> no cumple las condiciones
/// de adjudicabilidad del ranking confirmado o promoción desde lista de espera para ser otorgada.
/// </summary>
public sealed class PostulacionNoOtorgableException : DomainException
{
    public const string CodigoError = "POSTULACION_NO_OTORGABLE";

    public PostulacionNoOtorgableException(string? mensaje = null)
        : base(
            CodigoError,
            422,
            string.IsNullOrWhiteSpace(mensaje)
                ? "La postulación no es adjudicable y no puede transicionar al estado OTORGADA."
                : mensaje)
    {
    }
}
