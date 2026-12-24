using System.Security.Cryptography;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Almacenamiento;

/// <summary>
/// Adaptador de almacenamiento local en disco para desarrollo y pruebas de integración.
/// </summary>
public sealed class AlmacenamientoLocalArchivosBorrador : IAlmacenamientoArchivosBorrador
{
    private readonly string _rutaBaseAbsoluta;
    private readonly string _urlBase;
    private readonly TimeProvider _timeProvider;

    public AlmacenamientoLocalArchivosBorrador(
        OpcionesAlmacenamientoBorrador opciones,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(opciones);
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        _rutaBaseAbsoluta = Path.GetFullPath(opciones.Local.RutaBase);
        _urlBase = string.IsNullOrWhiteSpace(opciones.Local.UrlBase)
            ? "https://localhost/storage"
            : opciones.Local.UrlBase.TrimEnd('/');
    }

    public async Task<ResultadoArchivoAlmacenado> SubirAsync(
        Stream contenido,
        string tipoMime,
        string rutaLogica,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contenido);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipoMime);
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaLogica);

        var rutaNormalizada = NormalizarRutaLogica(rutaLogica);
        var rutaFisica = ResolverRutaFisica(rutaNormalizada);
        var directorio = Path.GetDirectoryName(rutaFisica);

        if (!string.IsNullOrEmpty(directorio))
        {
            Directory.CreateDirectory(directorio);
        }

        using var memoria = new MemoryStream();
        await contenido.CopyToAsync(memoria, cancellationToken);
        var bytes = memoria.ToArray();

        await File.WriteAllBytesAsync(rutaFisica, bytes, cancellationToken);

        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        return new ResultadoArchivoAlmacenado(rutaNormalizada, hash, bytes.LongLength);
    }

    public Task<UrlPrevisualizacionDocumento> GenerarUrlFirmadaLecturaAsync(
        string rutaAlmacenamiento,
        TimeSpan vigencia,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaAlmacenamiento);

        var rutaNormalizada = NormalizarRutaLogica(rutaAlmacenamiento);
        var expiraEn = _timeProvider.GetUtcNow().Add(vigencia);
        var url = $"{_urlBase}/{rutaNormalizada}?exp={expiraEn.ToUnixTimeSeconds()}";

        return Task.FromResult(new UrlPrevisualizacionDocumento(url, expiraEn));
    }

    public Task<ResultadoLecturaArchivo?> AbrirLecturaAsync(
        string rutaAlmacenamiento,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(rutaAlmacenamiento))
        {
            return Task.FromResult<ResultadoLecturaArchivo?>(null);
        }

        var rutaNormalizada = NormalizarRutaLogica(rutaAlmacenamiento);
        var rutaFisica = ResolverRutaFisica(rutaNormalizada);

        if (!File.Exists(rutaFisica))
        {
            return Task.FromResult<ResultadoLecturaArchivo?>(null);
        }

        var flujo = new FileStream(
            rutaFisica,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            useAsync: true);

        return Task.FromResult<ResultadoLecturaArchivo?>(
            new ResultadoLecturaArchivo(flujo, flujo.Length));
    }

    public Task EliminarAsync(
        string rutaAlmacenamiento,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(rutaAlmacenamiento))
        {
            return Task.CompletedTask;
        }

        var rutaNormalizada = NormalizarRutaLogica(rutaAlmacenamiento);
        var rutaFisica = ResolverRutaFisica(rutaNormalizada);

        if (File.Exists(rutaFisica))
        {
            File.Delete(rutaFisica);
        }

        return Task.CompletedTask;
    }

    private string ResolverRutaFisica(string rutaNormalizada)
    {
        var relativa = rutaNormalizada.Replace('/', Path.DirectorySeparatorChar);
        var combinada = Path.GetFullPath(Path.Combine(_rutaBaseAbsoluta, relativa));

        if (!combinada.StartsWith(_rutaBaseAbsoluta, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Ruta de almacenamiento fuera del directorio base permitido.");
        }

        return combinada;
    }

    private static string NormalizarRutaLogica(string ruta)
    {
        var limpia = ruta.Replace('\\', '/').Trim().TrimStart('/');
        if (limpia.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("La ruta lógica no puede contener segmentos relativos '..'.", nameof(ruta));
        }

        return limpia;
    }
}
