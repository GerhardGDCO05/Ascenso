namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// Se lanza cuando un evento o entidad de indicadores de Dirección contiene datos inválidos (RF-40).
/// </summary>
public sealed class IndicadorDireccionInvalidoException : DomainException
{
    public const string CodigoError = "INDICADOR_DIRECCION_INVALIDO";

    public IndicadorDireccionInvalidoException(string campo, string motivo)
        : base(CodigoError, 400, $"El indicador de dirección es inválido: {campo} {motivo}.")
    {
        Campo = campo;
    }

    public string Campo { get; }
}
