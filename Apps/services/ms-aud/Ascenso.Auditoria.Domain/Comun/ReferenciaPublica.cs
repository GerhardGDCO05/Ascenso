using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Ascenso.Auditoria.Domain.Comun;

/// <summary>
/// Referencias legibles para documentos y correos. Sustituyen a los UUID internos en lo que
/// lee una persona; las API y los archivos de datos conservan el identificador técnico.
/// </summary>
public static class ReferenciaPublica
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const string PrefijoVerificacion = "VER";
    private const int LongitudVerificacion = 26;

    /// <summary>Folio estable de una beca. Coincide con el que MS-BEC imprime en sus documentos.</summary>
    public static string Beca(Guid id) => Folio("BECA", id);

    public static string Donante(Guid id) => Folio("DON", id);

    public static string Programa(Guid id) => Folio("PRG", id);

    public static string Universidad(Guid id) => Folio("UNI", id);

    public static string Carrera(Guid id) => Folio("CAR", id);

    public static string Periodo(Guid id) => Folio("PER", id);

    /// <summary>
    /// Folio de una sola vía: sirve para reconocer el registro en un documento, no para buscarlo
    /// ni para acceder a él. Usa todos los bytes del UUIDv7 para no repetir folios de registros
    /// creados en el mismo milisegundo.
    /// </summary>
    public static string Folio(string prefijo, Guid id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefijo);
        var huella = SHA256.HashData(id.ToByteArray(bigEndian: true));
        Span<char> codigo = stackalloc char[12];
        for (var i = 0; i < codigo.Length; i++)
        {
            codigo[i] = Alfabeto[huella[i] & 31];
        }

        return $"{prefijo}-{codigo[..4]}-{codigo[4..8]}-{codigo[8..]}";
    }

    /// <summary>
    /// Código de verificación legible (<c>VER-XXXXXX-XXXXX-XXXXX-XXXXX-XXXXX</c>). A diferencia de
    /// los folios, es reversible: <see cref="IntentarLeerCodigoVerificacion"/> recupera el UUID.
    /// </summary>
    public static string CodigoVerificacion(Guid id)
    {
        var bytes = id.ToByteArray(bigEndian: true);
        var valor = new UInt128(
            BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(0, 8)),
            BinaryPrimitives.ReadUInt64BigEndian(bytes.AsSpan(8, 8)));
        Span<char> codigo = stackalloc char[LongitudVerificacion];
        for (var i = LongitudVerificacion - 1; i >= 0; i--)
        {
            codigo[i] = Alfabeto[(int)(valor & 31)];
            valor >>= 5;
        }

        return $"{PrefijoVerificacion}-{codigo[..6]}-{codigo[6..11]}-{codigo[11..16]}-{codigo[16..21]}-{codigo[21..]}";
    }

    /// <summary>
    /// Acepta el código legible o el UUID de las constancias anteriores. Ignora mayúsculas,
    /// guiones y espacios, y corrige las confusiones habituales (O por 0, I y L por 1).
    /// </summary>
    public static bool IntentarLeerCodigoVerificacion(string? texto, out Guid id)
    {
        id = Guid.Empty;
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var limpio = texto.Trim();
        if (Guid.TryParse(limpio, out id))
        {
            return id != Guid.Empty;
        }

        Span<char> normalizado = stackalloc char[limpio.Length];
        var largo = 0;
        foreach (var c in limpio)
        {
            if (c is '-' or ' ')
            {
                continue;
            }

            normalizado[largo++] = char.ToUpperInvariant(c) switch
            {
                'O' => '0',
                'I' or 'L' => '1',
                var otro => otro,
            };
        }

        var cuerpo = normalizado[..largo];
        if (!cuerpo.StartsWith(PrefijoVerificacion, StringComparison.Ordinal))
        {
            return false;
        }

        cuerpo = cuerpo[PrefijoVerificacion.Length..];
        if (cuerpo.Length != LongitudVerificacion || cuerpo[0] > '7')
        {
            return false;
        }

        UInt128 valor = 0;
        foreach (var c in cuerpo)
        {
            var digito = Alfabeto.IndexOf(c, StringComparison.Ordinal);
            if (digito < 0)
            {
                return false;
            }

            valor = (valor << 5) | (uint)digito;
        }

        Span<byte> bytes = stackalloc byte[16];
        BinaryPrimitives.WriteUInt64BigEndian(bytes[..8], (ulong)(valor >> 64));
        BinaryPrimitives.WriteUInt64BigEndian(bytes[8..], (ulong)valor);

        id = new Guid(bytes, bigEndian: true);
        return id != Guid.Empty;
    }
}
