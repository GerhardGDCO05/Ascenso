namespace Ascenso.Programas.Domain.Excepciones;

public sealed class CalendarioAcademicoInvalidoException : DomainException
{
    public const string CodigoError = "CALENDARIO_ACADEMICO_INVALIDO";

    public CalendarioAcademicoInvalidoException(string detalle)
        : base(CodigoError, 400, detalle)
    {
    }
}
