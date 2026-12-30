using System.Security.Cryptography;

namespace Ascenso.Becas.Domain.Otorgamiento.Servicios;

/// <summary>Referencia pública estable para una beca. No concede acceso al recurso.</summary>
public static class FolioBeca
{
    private const string Alfabeto = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static string Crear(Guid becaId)
    {
        // El prefijo de UUIDv7 contiene la fecha. Usamos todos sus bytes para
        // distinguir emisiones simultáneas y reproducir el folio al reintentar.
        var huella = SHA256.HashData(becaId.ToByteArray(bigEndian: true));
        Span<char> codigo = stackalloc char[12];
        for (var i = 0; i < codigo.Length; i++)
        {
            codigo[i] = Alfabeto[huella[i] & 31];
        }

        return $"BECA-{codigo[..4]}-{codigo[4..8]}-{codigo[8..]}";
    }
}
