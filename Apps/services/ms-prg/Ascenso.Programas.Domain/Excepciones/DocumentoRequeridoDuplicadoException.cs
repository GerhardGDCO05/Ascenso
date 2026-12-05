namespace Ascenso.Programas.Domain.Excepciones;

public sealed class DocumentoRequeridoDuplicadoException : DomainException
{
    public const string CodigoError = "DOCUMENTO_REQUERIDO_DUPLICADO";

    public DocumentoRequeridoDuplicadoException(Guid convocatoriaId, string nombre)
        : base(
            CodigoError,
            409,
            $"Ya existe un documento requerido con el nombre '{nombre}' en la convocatoria '{convocatoriaId}'.")
    {
        ConvocatoriaId = convocatoriaId;
        Nombre = nombre;
    }

    public Guid ConvocatoriaId { get; }

    public string Nombre { get; }
}
