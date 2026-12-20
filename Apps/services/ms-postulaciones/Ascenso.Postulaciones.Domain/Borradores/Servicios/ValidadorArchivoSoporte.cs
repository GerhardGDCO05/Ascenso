using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Domain.Borradores.Servicios;

/// <summary>
/// Valida que un archivo de soporte cumpla tamaño, tipo MIME e integridad binaria (magic bytes)
/// frente al requisito configurado en la convocatoria.
/// </summary>
public static class ValidadorArchivoSoporte
{
    public const int TamanioMaximoPermitidoMb = 5;
    public const long TamanioMaximoPermitidoBytes = TamanioMaximoPermitidoMb * 1024L * 1024L;

    private static readonly byte[] _firmaPdf = [0x25, 0x50, 0x44, 0x46, 0x2D]; // %PDF-
    private static readonly byte[] _firmaJpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] _firmaPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static string Validar(
        DocumentoRequeridoConvocatoria requisito,
        string nombreArchivoOriginal,
        string tipoMime,
        long tamanioBytes,
        ReadOnlySpan<byte> encabezado)
    {
        ArgumentNullException.ThrowIfNull(requisito);

        if (string.IsNullOrWhiteSpace(nombreArchivoOriginal))
        {
            throw new DocumentoSoporteInvalidoException("El nombre del archivo es obligatorio.");
        }

        if (tamanioBytes <= 0 || encabezado.IsEmpty)
        {
            throw new DocumentoSoporteInvalidoException("El archivo cargado está vacío o corrupto.");
        }

        var limiteMb = Math.Clamp(requisito.TamanioMaximoMb, 1, TamanioMaximoPermitidoMb);
        var limiteBytes = limiteMb * 1024L * 1024L;

        if (tamanioBytes > limiteBytes)
        {
            throw new DocumentoSoporteInvalidoException(
                $"El archivo '{nombreArchivoOriginal.Trim()}' excede el tamaño máximo permitido de {limiteMb} MB.");
        }

        var mimeNormalizado = NormalizarMime(tipoMime);
        if (string.IsNullOrEmpty(mimeNormalizado))
        {
            throw new DocumentoSoporteInvalidoException("Debe indicar el tipo de contenido (MIME) del archivo.");
        }

        var mimesPermitidos = requisito.TiposMimePermitidos
            .Select(NormalizarMime)
            .Where(m => !string.IsNullOrEmpty(m))
            .ToHashSet(StringComparer.Ordinal);

        if (!mimesPermitidos.Contains(mimeNormalizado))
        {
            throw new DocumentoSoporteInvalidoException(
                $"El formato '{mimeNormalizado}' no está permitido para '{requisito.Nombre}'.");
        }

        ValidarIntegridadCabecera(mimeNormalizado, encabezado);

        return mimeNormalizado;
    }

    private static string NormalizarMime(string? tipoMime)
    {
        if (string.IsNullOrWhiteSpace(tipoMime))
        {
            return string.Empty;
        }

        var normalizado = tipoMime.Trim().ToLowerInvariant();
        return normalizado == "image/jpg" ? "image/jpeg" : normalizado;
    }

    private static void ValidarIntegridadCabecera(string mimeNormalizado, ReadOnlySpan<byte> encabezado)
    {
        if (mimeNormalizado == "application/pdf" && !encabezado.StartsWith(_firmaPdf))
        {
            throw new DocumentoSoporteInvalidoException(
                "El archivo PDF está corrupto o no corresponde a un documento PDF válido.");
        }

        if (mimeNormalizado == "image/jpeg" && !encabezado.StartsWith(_firmaJpeg))
        {
            throw new DocumentoSoporteInvalidoException(
                "La imagen JPEG está corrupta o no corresponde a un archivo JPG/JPEG válido.");
        }

        if (mimeNormalizado == "image/png" && !encabezado.StartsWith(_firmaPng))
        {
            throw new DocumentoSoporteInvalidoException(
                "La imagen PNG está corrupta o no corresponde a un archivo PNG válido.");
        }
    }
}
