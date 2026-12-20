using Ascenso.Programas.Domain.Comun;
using Ascenso.Programas.Domain.Excepciones;

namespace Ascenso.Programas.Domain.Convocatorias.Entidades;

/// <summary>
/// Documento de soporte exigido por una convocatoria.
/// </summary>
public sealed class DocumentoRequerido : EntidadAuditable
{
    public const int TamanioMaximoPermitidoMb = 5;

    private DocumentoRequerido()
    {
    }

    private DocumentoRequerido(
        Guid id,
        Guid convocatoriaId,
        string tipoDocumento,
        string nombre,
        string? descripcion,
        bool obligatorio,
        IReadOnlyList<string> tiposMimePermitidos,
        int tamanioMaximoMb,
        DateTimeOffset fechaCreacion,
        Guid usuarioCreacionId)
        : base(id, fechaCreacion, usuarioCreacionId)
    {
        ConvocatoriaId = convocatoriaId;
        TipoDocumento = tipoDocumento;
        Nombre = nombre;
        Descripcion = descripcion;
        Obligatorio = obligatorio;
        TiposMimePermitidos = tiposMimePermitidos;
        TamanioMaximoMb = tamanioMaximoMb;
    }

    public Guid ConvocatoriaId { get; private set; }

    public string TipoDocumento { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public bool Obligatorio { get; private set; }

    public IReadOnlyList<string> TiposMimePermitidos { get; private set; } = Array.Empty<string>();

    public int TamanioMaximoMb { get; private set; }

    internal static DocumentoRequerido Crear(
        Guid convocatoriaId,
        string tipoDocumento,
        string nombre,
        string? descripcion,
        bool obligatorio,
        IReadOnlyCollection<string> tiposMimePermitidos,
        int tamanioMaximoMb,
        Guid usuarioCreacionId,
        DateTimeOffset fechaCreacion)
    {
        if (convocatoriaId == Guid.Empty)
        {
            throw new DocumentoRequeridoInvalidoException("la convocatoria asociada es obligatoria.");
        }

        var (tipoNormalizado, nombreNormalizado, descripcionNormalizada, mimesNormalizados) =
            NormalizarYValidar(tipoDocumento, nombre, descripcion, tiposMimePermitidos, tamanioMaximoMb);

        var fechaUtc = fechaCreacion.ToUniversalTime();

        return new DocumentoRequerido(
            UuidV7.Nuevo(fechaUtc),
            convocatoriaId,
            tipoNormalizado,
            nombreNormalizado,
            descripcionNormalizada,
            obligatorio,
            mimesNormalizados,
            tamanioMaximoMb,
            fechaUtc,
            usuarioCreacionId);
    }

    internal void Actualizar(
        string tipoDocumento,
        string nombre,
        string? descripcion,
        bool obligatorio,
        IReadOnlyCollection<string> tiposMimePermitidos,
        int tamanioMaximoMb,
        Guid usuarioModificacionId,
        DateTimeOffset fechaModificacion)
    {
        var (tipoNormalizado, nombreNormalizado, descripcionNormalizada, mimesNormalizados) =
            NormalizarYValidar(tipoDocumento, nombre, descripcion, tiposMimePermitidos, tamanioMaximoMb);

        TipoDocumento = tipoNormalizado;
        Nombre = nombreNormalizado;
        Descripcion = descripcionNormalizada;
        Obligatorio = obligatorio;
        TiposMimePermitidos = mimesNormalizados;
        TamanioMaximoMb = tamanioMaximoMb;

        ActualizarAuditoria(usuarioModificacionId, fechaModificacion);
    }

    private static (
        string TipoNormalizado,
        string NombreNormalizado,
        string? DescripcionNormalizada,
        IReadOnlyList<string> MimesNormalizados) NormalizarYValidar(
        string tipoDocumento,
        string nombre,
        string? descripcion,
        IReadOnlyCollection<string> tiposMimePermitidos,
        int tamanioMaximoMb)
    {
        if (string.IsNullOrWhiteSpace(tipoDocumento))
        {
            throw new DocumentoRequeridoInvalidoException("el tipo de documento es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new DocumentoRequeridoInvalidoException("el nombre del documento es obligatorio.");
        }

        if (tamanioMaximoMb <= 0 || tamanioMaximoMb > TamanioMaximoPermitidoMb)
        {
            throw new DocumentoRequeridoInvalidoException(
                $"el tamaño máximo permitido debe estar entre 1 y {TamanioMaximoPermitidoMb} MB.");
        }

        ArgumentNullException.ThrowIfNull(tiposMimePermitidos);

        var mimesNormalizados = tiposMimePermitidos
            .Where(mime => !string.IsNullOrWhiteSpace(mime))
            .Select(mime => mime.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (mimesNormalizados.Length == 0)
        {
            throw new DocumentoRequeridoInvalidoException("debe indicar al menos un tipo MIME permitido.");
        }

        return (
            tipoDocumento.Trim().ToUpperInvariant(),
            nombre.Trim(),
            string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Array.AsReadOnly(mimesNormalizados));
    }
}
