using System.Net;
using System.Security.Cryptography;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Google;
using Google.Cloud.Storage.V1;

namespace Ascenso.Postulaciones.Infrastructure.Adapters.Almacenamiento;

/// <summary>
/// Abstracción sobre Google Cloud Storage / Firebase Storage para permitir pruebas aisladas.
/// </summary>
public interface IAlmacenObjetosFirebaseBorrador
{
    Task SubirAsync(
        string bucket,
        string objeto,
        string tipoMime,
        Stream contenido,
        CancellationToken cancellationToken);

    Task<string> CrearUrlFirmadaLecturaAsync(
        string bucket,
        string objeto,
        TimeSpan vigencia,
        CancellationToken cancellationToken);

    Task<bool> DescargarAsync(
        string bucket,
        string objeto,
        Stream destino,
        CancellationToken cancellationToken);

    Task EliminarAsync(
        string bucket,
        string objeto,
        CancellationToken cancellationToken);
}

public sealed class AlmacenObjetosGoogleCloudStorageBorrador : IAlmacenObjetosFirebaseBorrador
{
    private readonly StorageClient _cliente;

    public AlmacenObjetosGoogleCloudStorageBorrador(StorageClient cliente)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
    }

    public async Task SubirAsync(
        string bucket,
        string objeto,
        string tipoMime,
        Stream contenido,
        CancellationToken cancellationToken)
    {
        await _cliente.UploadObjectAsync(
            bucket,
            objeto,
            tipoMime,
            contenido,
            options: null,
            cancellationToken: cancellationToken);
    }

    public async Task EliminarAsync(
        string bucket,
        string objeto,
        CancellationToken cancellationToken)
    {
        try
        {
            await _cliente.DeleteObjectAsync(
                bucket,
                objeto,
                options: null,
                cancellationToken: cancellationToken);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            // El objeto ya no existe: la eliminación es idempotente.
        }
    }

    public Task<string> CrearUrlFirmadaLecturaAsync(
        string bucket,
        string objeto,
        TimeSpan vigencia,
        CancellationToken cancellationToken)
        => _cliente.CreateUrlSigner().SignAsync(
            bucket,
            objeto,
            vigencia,
            HttpMethod.Get,
            SigningVersion.V4,
            cancellationToken);

    public async Task<bool> DescargarAsync(
        string bucket,
        string objeto,
        Stream destino,
        CancellationToken cancellationToken)
    {
        try
        {
            await _cliente.DownloadObjectAsync(
                bucket,
                objeto,
                destino,
                options: null,
                cancellationToken: cancellationToken);
            return true;
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }
}

/// <summary>
/// Adaptador privado de almacenamiento en Firebase Storage (Google Cloud Storage) con URLs firmadas temporales.
/// </summary>
public sealed class AlmacenamientoFirebaseArchivosBorrador : IAlmacenamientoArchivosBorrador
{
    private readonly IAlmacenObjetosFirebaseBorrador _objetos;
    private readonly string _bucket;
    private readonly TimeProvider _timeProvider;
    private readonly Uri? _hostPublicoEmulador;

    public AlmacenamientoFirebaseArchivosBorrador(
        IAlmacenObjetosFirebaseBorrador objetos,
        OpcionesAlmacenamientoBorrador opciones,
        TimeProvider timeProvider)
    {
        _objetos = objetos ?? throw new ArgumentNullException(nameof(objetos));
        ArgumentNullException.ThrowIfNull(opciones);
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        if (string.IsNullOrWhiteSpace(opciones.Firebase.Bucket))
        {
            throw new InvalidOperationException(
                "El bucket de Firebase es obligatorio cuando el proveedor de almacenamiento es Firebase.");
        }

        _bucket = opciones.Firebase.Bucket.Trim();

        if (opciones.Firebase.EmulatorHost is null)
        {
            if (opciones.Firebase.EmulatorPublicHost is not null)
            {
                throw new InvalidOperationException(
                    "El host público del emulador requiere configurar también el host del emulador.");
            }
        }
        else
        {
            _hostPublicoEmulador = FirebaseStorageEmuladorBorrador.CrearBaseUri(
                opciones.Firebase.EmulatorPublicHost ?? opciones.Firebase.EmulatorHost);
        }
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

        var objeto = NormalizarObjeto(rutaLogica);

        using var memoria = new MemoryStream();
        await contenido.CopyToAsync(memoria, cancellationToken);
        var bytes = memoria.ToArray();
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        memoria.Position = 0;

        try
        {
            await _objetos.SubirAsync(_bucket, objeto, tipoMime, memoria, cancellationToken);
        }
        catch (Exception ex) when (ex is GoogleApiException or HttpRequestException)
        {
            throw new DependenciaNoDisponibleException(
                "No fue posible almacenar el documento en Firebase Storage.");
        }

        return new ResultadoArchivoAlmacenado($"gs://{_bucket}/{objeto}", hash, bytes.LongLength);
    }

    public async Task<UrlPrevisualizacionDocumento> GenerarUrlFirmadaLecturaAsync(
        string rutaAlmacenamiento,
        TimeSpan vigencia,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaAlmacenamiento);

        var objeto = ExtraerNombreObjeto(rutaAlmacenamiento);
        var expiraEn = _timeProvider.GetUtcNow().Add(vigencia);

        if (_hostPublicoEmulador is not null)
        {
            var urlEmulador = FirebaseStorageEmuladorBorrador.CrearUrlLectura(
                _hostPublicoEmulador,
                _bucket,
                objeto);

            return new UrlPrevisualizacionDocumento(urlEmulador, expiraEn);
        }

        try
        {
            var url = await _objetos.CrearUrlFirmadaLecturaAsync(
                _bucket,
                objeto,
                vigencia,
                cancellationToken);

            return new UrlPrevisualizacionDocumento(url, expiraEn);
        }
        catch (Exception ex) when (ex is GoogleApiException or HttpRequestException)
        {
            throw new DependenciaNoDisponibleException(
                "No fue posible generar la URL firmada de previsualización en Firebase Storage.");
        }
    }

    public async Task<ResultadoLecturaArchivo?> AbrirLecturaAsync(
        string rutaAlmacenamiento,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rutaAlmacenamiento))
        {
            return null;
        }

        var objeto = ExtraerNombreObjeto(rutaAlmacenamiento);
        var memoria = new MemoryStream();

        try
        {
            var encontrado = await _objetos.DescargarAsync(_bucket, objeto, memoria, cancellationToken);
            if (!encontrado)
            {
                await memoria.DisposeAsync();
                return null;
            }

            memoria.Position = 0;
            return new ResultadoLecturaArchivo(memoria, memoria.Length);
        }
        catch (Exception ex) when (ex is GoogleApiException or HttpRequestException)
        {
            await memoria.DisposeAsync();
            throw new DependenciaNoDisponibleException(
                "No fue posible leer el documento desde Firebase Storage.");
        }
    }

    public async Task EliminarAsync(
        string rutaAlmacenamiento,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rutaAlmacenamiento))
        {
            return;
        }

        var objeto = ExtraerNombreObjeto(rutaAlmacenamiento);
        await _objetos.EliminarAsync(_bucket, objeto, cancellationToken);
    }

    private string ExtraerNombreObjeto(string referencia)
    {
        if (Uri.TryCreate(referencia, UriKind.Absolute, out var uri)
            && string.Equals(uri.Scheme, "gs", StringComparison.OrdinalIgnoreCase))
        {
            if (!string.Equals(uri.Host, _bucket, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"El bucket '{uri.Host}' no coincide con el bucket configurado '{_bucket}'.");
            }

            return NormalizarObjeto(Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')));
        }

        return NormalizarObjeto(referencia);
    }

    private static string NormalizarObjeto(string ruta)
        => ruta.Replace('\\', '/').Trim().TrimStart('/');
}
