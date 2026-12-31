using System.Globalization;
using System.Security.Cryptography;
using Ascenso.Auditoria.Application.AuditoriaExterna.Puertos;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Agregados;
using Ascenso.Auditoria.Domain.AuditoriaExterna.Servicios;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Excepciones;
using Ascenso.Auditoria.Domain.Interfaces;

namespace Ascenso.Auditoria.Application.AuditoriaExterna.Comandos;

/// <summary>
/// Pide el paquete de auditoría de una plantilla. <paramref name="Verificado2FA"/> lo
/// acredita la API a partir de los claims del token.
/// </summary>
public sealed record GenerarPaqueteAuditoriaCommand(Guid PlantillaId, Guid UsuarioId, bool Verificado2FA);

/// <summary>
/// ZIP listo para descargar.
/// </summary>
public sealed record PaqueteAuditoriaDescargable(
    Guid CodigoVerificacion,
    string NombreArchivo,
    string HashSha256,
    string NetoDesembolsadoPorMoneda,
    byte[] Contenido);

/// <summary>
/// Genera el paquete descargable para entes reguladores o auditores externos (HU-36B):
/// lee los datos de la plantilla, calcula el resumen, arma el ZIP, comprueba que las sumas
/// de los archivos cuadren con el resumen y deja constancia con la huella SHA-256.
/// </summary>
public sealed class GenerarPaqueteAuditoriaCommandHandler
{
    private readonly IPlantillaExportacionRepository _plantillas;
    private readonly IPaqueteAuditoriaLectura _lectura;
    private readonly IGeneradorPaqueteAuditoria _generador;
    private readonly IExportacionAuditoriaExternaRepository _exportaciones;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public GenerarPaqueteAuditoriaCommandHandler(
        IPlantillaExportacionRepository plantillas,
        IPaqueteAuditoriaLectura lectura,
        IGeneradorPaqueteAuditoria generador,
        IExportacionAuditoriaExternaRepository exportaciones,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _plantillas = plantillas ?? throw new ArgumentNullException(nameof(plantillas));
        _lectura = lectura ?? throw new ArgumentNullException(nameof(lectura));
        _generador = generador ?? throw new ArgumentNullException(nameof(generador));
        _exportaciones = exportaciones ?? throw new ArgumentNullException(nameof(exportaciones));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<PaqueteAuditoriaDescargable> HandleAsync(GenerarPaqueteAuditoriaCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!command.Verificado2FA)
        {
            throw new SegundoFactorNoVerificadoException();
        }

        var plantilla = await _plantillas.ObtenerPorIdAsync(command.PlantillaId, cancellationToken)
            ?? throw new PlantillaExportacionNoEncontradaException(command.PlantillaId);
        plantilla.ExigirActiva();

        var ahora = _timeProvider.GetUtcNow();
        var datos = await _lectura.ObtenerDatosAsync(plantilla, ahora, cancellationToken);
        var resumen = ConsolidadorPaqueteAuditoria.Resumir(datos, ahora);
        var codigo = UuidV7.Nuevo(ahora);

        var paquete = _generador.Generar(plantilla, datos, resumen, new SelloPaquete(codigo, ahora));
        ConsolidadorPaqueteAuditoria.ExigirSumasCuadradas(resumen, paquete.Sumas);

        var hash = Convert.ToHexStringLower(SHA256.HashData(paquete.Zip));
        var exportacion = ExportacionAuditoriaExterna.Registrar(
            codigo,
            plantilla,
            command.UsuarioId,
            command.Verificado2FA,
            sumatoriaVerificada: true,
            resumen.NetoPorMonedaTexto(),
            resumen.NumeroMovimientos,
            resumen.NumeroBecarios,
            ahora,
            hash,
            paquete.Zip.LongLength,
            ahora);

        await _unitOfWork.EjecutarEnTransaccionAsync(token => _exportaciones.AgregarAsync(exportacion, token), cancellationToken);

        var nombre = string.Create(CultureInfo.InvariantCulture, $"paquete-auditoria-{ahora:yyyyMMdd}-{ReferenciaPublica.CodigoVerificacion(codigo).ToLowerInvariant()}.zip");
        return new PaqueteAuditoriaDescargable(codigo, nombre, hash, exportacion.NetoDesembolsadoPorMoneda, paquete.Zip);
    }
}
