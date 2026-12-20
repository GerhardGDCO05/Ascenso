namespace Ascenso.Postulaciones.Domain.Excepciones;

/// <summary>
/// Se produce cuando el postulante intenta enviar su borrador sin haber cargado
/// todos los documentos obligatorios exigidos por la convocatoria.
/// </summary>
public sealed class DocumentosObligatoriosIncompletosException : DomainException
{
    public const string CodigoError = "DOCUMENTOS_OBLIGATORIOS_INCOMPLETOS";

    public DocumentosObligatoriosIncompletosException(
        IReadOnlyList<string> documentosFaltantes,
        string? mensaje = null)
        : base(
            CodigoError,
            422,
            ConstruirMensaje(documentosFaltantes, mensaje))
    {
        DocumentosFaltantes = documentosFaltantes?.ToArray() ?? [];
    }

    public IReadOnlyList<string> DocumentosFaltantes { get; }

    private static string ConstruirMensaje(
        IReadOnlyList<string>? documentosFaltantes,
        string? mensaje)
    {
        if (!string.IsNullOrWhiteSpace(mensaje))
        {
            return mensaje;
        }

        if (documentosFaltantes is null || documentosFaltantes.Count == 0)
        {
            return "Faltan documentos obligatorios por cargar antes de enviar la postulación.";
        }

        return $"Faltan documentos obligatorios por cargar antes de enviar la postulación: {string.Join(", ", documentosFaltantes)}.";
    }
}
