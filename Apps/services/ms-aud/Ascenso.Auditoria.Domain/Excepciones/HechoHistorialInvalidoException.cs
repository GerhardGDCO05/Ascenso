namespace Ascenso.Auditoria.Domain.Excepciones;

/// <summary>
/// Se lanza cuando un hecho del historial del becario no trae los identificadores
/// o códigos obligatorios del contrato <c>HechoHistorialBecario</c> (RF-28).
/// </summary>
public sealed class HechoHistorialInvalidoException : DomainException
{
    public const string CodigoError = "HECHO_HISTORIAL_INVALIDO";

    public HechoHistorialInvalidoException(string campo, string motivo)
        : base(CodigoError, 400, $"El hecho del historial es inválido: {campo} {motivo}.")
    {
        Campo = campo;
    }

    public string Campo { get; }
}
