using System.Globalization;
using System.Security.Cryptography;
using Ascenso.Auditoria.Application.Reportes.Consultas.ObtenerReporteImpactoDonante;
using Ascenso.Auditoria.Application.Reportes.Puertos;
using Ascenso.Auditoria.Domain.Comun;
using Ascenso.Auditoria.Domain.Interfaces;
using Ascenso.Auditoria.Domain.Reportes.Agregados;
using Ascenso.Auditoria.Domain.Reportes.Enums;

namespace Ascenso.Auditoria.Application.Reportes.Comandos.ExportarReporteImpacto;

/// <summary>
/// Pide exportar el reporte de impacto de un donante en PDF o Excel (HU-33B).
/// </summary>
public sealed record ExportarReporteImpactoCommand(
    Guid DonanteId,
    FormatoExportacion Formato,
    Guid UsuarioId,
    Guid? PeriodoAcademicoId = null,
    Guid? ProgramaBecaId = null);

/// <summary>
/// Archivo listo para descargar, con su código de verificación y su huella.
/// </summary>
public sealed record ArchivoExportado(
    Guid ExportacionId,
    string NombreArchivo,
    string TipoMime,
    string HashSha256,
    DateTimeOffset FechaCorte,
    byte[] Contenido);

/// <summary>
/// Genera el reporte anonimizado de HU-33A, lo convierte al formato pedido con el
/// sello institucional y la fecha de corte, y deja constancia de la exportación.
/// </summary>
public sealed class ExportarReporteImpactoCommandHandler
{
    private readonly ObtenerReporteImpactoDonanteQueryHandler _obtenerReporte;
    private readonly IGeneradorDocumentoImpacto _generador;
    private readonly IExportacionReporteRepository _repositorio;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ExportarReporteImpactoCommandHandler(
        ObtenerReporteImpactoDonanteQueryHandler obtenerReporte,
        IGeneradorDocumentoImpacto generador,
        IExportacionReporteRepository repositorio,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _obtenerReporte = obtenerReporte ?? throw new ArgumentNullException(nameof(obtenerReporte));
        _generador = generador ?? throw new ArgumentNullException(nameof(generador));
        _repositorio = repositorio ?? throw new ArgumentNullException(nameof(repositorio));
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<ArchivoExportado> HandleAsync(ExportarReporteImpactoCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.UsuarioId == Guid.Empty)
        {
            throw new ArgumentException("El usuario que exporta es obligatorio.", nameof(command));
        }

        var reporte = await _obtenerReporte.HandleAsync(
            new ObtenerReporteImpactoDonanteQuery(command.DonanteId, command.PeriodoAcademicoId, command.ProgramaBecaId),
            cancellationToken);

        var ahora = _timeProvider.GetUtcNow();
        var exportacionId = UuidV7.Nuevo(ahora);
        var contenido = _generador.Generar(
            reporte,
            new SelloInstitucional(exportacionId, ahora, command.PeriodoAcademicoId, command.ProgramaBecaId),
            command.Formato);
        var hash = Convert.ToHexStringLower(SHA256.HashData(contenido));

        var exportacion = ExportacionReporteImpacto.Registrar(
            exportacionId,
            command.UsuarioId,
            command.DonanteId,
            command.PeriodoAcademicoId,
            command.ProgramaBecaId,
            command.Formato,
            reporte.FechaCorte,
            hash,
            contenido.LongLength,
            reporte.NumeroBecariosFinanciados,
            reporte.IncluyeCasosIndividualesConConsentimiento,
            ahora);

        await _unitOfWork.EjecutarEnTransaccionAsync(token => _repositorio.AgregarAsync(exportacion, token), cancellationToken);

        var nombre = string.Create(
            CultureInfo.InvariantCulture,
            $"impacto-{ReferenciaPublica.Donante(command.DonanteId).ToLowerInvariant()}-{reporte.FechaCorte:yyyyMMdd}.{command.Formato.Extension()}");

        return new ArchivoExportado(exportacionId, nombre, command.Formato.TipoMime(), hash, reporte.FechaCorte, contenido);
    }
}
