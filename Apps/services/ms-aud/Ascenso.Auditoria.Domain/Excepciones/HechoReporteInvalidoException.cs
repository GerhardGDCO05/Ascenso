namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// Se lanza cuando un hecho de reportería no trae los datos obligatorios del
/// contrato <c>HechoReporteInstitucional</c> (RF-34).
/// </summary>
public sealed class HechoReporteInvalidoException : DomainException
{
    public const string CodigoError = "HECHO_REPORTE_INVALIDO";

    public HechoReporteInvalidoException(string campo, string motivo)
        : base(CodigoError, 400, $"El hecho de reportería es inválido: {campo} {motivo}.")
    {
        Campo = campo;
    }

    public string Campo { get; }
}
