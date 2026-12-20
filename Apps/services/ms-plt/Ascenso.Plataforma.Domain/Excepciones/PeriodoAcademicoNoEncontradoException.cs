namespace Ascenso.Plataforma.Domain.Excepciones;

/// <summary>
/// El periodo académico solicitado no existe (HTTP 404).
/// </summary>
public sealed class PeriodoAcademicoNoEncontradoException : DomainException
{
    public const string CodigoError = "PERIODO_ACADEMICO_NO_ENCONTRADO";

    public PeriodoAcademicoNoEncontradoException(string? mensaje = null)
        : base(
            CodigoError,
            404,
            string.IsNullOrWhiteSpace(mensaje)
                ? "El periodo académico solicitado no existe."
                : mensaje)
    {
    }
}
