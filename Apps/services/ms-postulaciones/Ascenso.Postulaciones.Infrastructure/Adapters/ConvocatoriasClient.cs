using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Domain.Enums;
using Ascenso.Postulaciones.Domain.Excepciones;
using Ascenso.Postulaciones.Domain.Interfaces;
using Ascenso.Postulaciones.Domain.Interfaces.Contratos;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ascenso.Postulaciones.Infrastructure.Adapters;

/// <summary>
/// Cliente HTTP fail-closed para consultar convocatorias en MS-PRG.
/// </summary>
public sealed class ConvocatoriasClient : IConvocatoriasClient
{
    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    private static readonly Action<ILogger, string, Exception?> _logFalloConsulta =
        LoggerMessage.Define<string>(
            LogLevel.Warning,
            new EventId(1, nameof(ConvocatoriasClient)),
            "No fue posible consultar {Operacion} de convocatorias desde MS-PRG.");

    private readonly HttpClient _httpClient;
    private readonly IOptions<ServiciosExternosOptions> _serviciosOptions;
    private readonly ILogger<ConvocatoriasClient> _logger;

    public ConvocatoriasClient(
        HttpClient httpClient,
        IOptions<ServiciosExternosOptions> serviciosOptions,
        ILogger<ConvocatoriasClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _serviciosOptions = serviciosOptions ?? throw new ArgumentNullException(nameof(serviciosOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<ConvocatoriaAbiertaInformacion>> ConsultarAbiertasAsync(
        CancellationToken cancellationToken = default)
    {
        const string rutaRelativa = "internal/v1/convocatorias/abiertas";

        if (!IntentarResolverUriConsulta(rutaRelativa, out var uriConsulta))
        {
            throw new DependenciaNoDisponibleException(
                "El servicio de programas para consultar convocatorias no está configurado.");
        }

        try
        {
            using var respuesta = await _httpClient.GetAsync(uriConsulta, cancellationToken);

            if (!respuesta.IsSuccessStatusCode)
            {
                _logFalloConsulta(_logger, "convocatorias abiertas", null);
                throw new DependenciaNoDisponibleException(
                    $"El servicio de convocatorias respondió con código {(int)respuesta.StatusCode}.");
            }

            var lista = await respuesta.Content
                .ReadFromJsonAsync<IReadOnlyList<ConvocatoriaAbiertaRespuestaDto?>>(_opcionesJson, cancellationToken);

            if (lista is null)
            {
                _logFalloConsulta(_logger, "convocatorias abiertas", null);
                throw new DependenciaNoDisponibleException(
                    "La respuesta de convocatorias abiertas de MS-PRG es inválida.");
            }

            return lista.Select(MapearAbierta).ToArray();
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("La consulta de convocatorias abiertas fue cancelada.", ex, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            _logFalloConsulta(_logger, "convocatorias abiertas", ex);
            throw new DependenciaNoDisponibleException(
                "Tiempo de espera agotado al consultar las convocatorias abiertas.");
        }
        catch (HttpRequestException ex)
        {
            _logFalloConsulta(_logger, "convocatorias abiertas", ex);
            throw new DependenciaNoDisponibleException(
                "Error de comunicación al consultar las convocatorias abiertas.");
        }
        catch (JsonException ex)
        {
            _logFalloConsulta(_logger, "convocatorias abiertas", ex);
            throw new DependenciaNoDisponibleException(
                "Respuesta JSON inválida al consultar las convocatorias abiertas.");
        }
        catch (ArgumentException ex)
        {
            _logFalloConsulta(_logger, "convocatorias abiertas", ex);
            throw new DependenciaNoDisponibleException(
                "Datos inválidos en la respuesta de convocatorias abiertas.");
        }
    }

    public async Task<ConvocatoriaInformacion?> ObtenerPorIdAsync(
        Guid convocatoriaId,
        CancellationToken cancellationToken = default)
    {
        if (convocatoriaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador de la convocatoria es obligatorio.",
                nameof(convocatoriaId));
        }

        var rutaRelativa = $"internal/v1/convocatorias/{convocatoriaId:D}";

        if (!IntentarResolverUriConsulta(rutaRelativa, out var uriConsulta))
        {
            throw new DependenciaNoDisponibleException(
                "El servicio de programas para consultar convocatorias no está configurado.");
        }

        try
        {
            using var respuesta = await _httpClient.GetAsync(uriConsulta, cancellationToken);

            if (respuesta.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!respuesta.IsSuccessStatusCode)
            {
                _logFalloConsulta(_logger, $"convocatoria {convocatoriaId:D}", null);
                throw new DependenciaNoDisponibleException(
                    $"El servicio de convocatorias respondió con código {(int)respuesta.StatusCode}.");
            }

            var dto = await respuesta.Content
                .ReadFromJsonAsync<ConvocatoriaDetalleRespuestaDto>(_opcionesJson, cancellationToken);

            if (dto is null)
            {
                _logFalloConsulta(_logger, $"convocatoria {convocatoriaId:D}", null);
                throw new DependenciaNoDisponibleException(
                    "La respuesta del detalle de convocatoria de MS-PRG es inválida.");
            }

            return MapearDetalle(dto, convocatoriaId);
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException("La consulta del detalle de convocatoria fue cancelada.", ex, cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            _logFalloConsulta(_logger, $"convocatoria {convocatoriaId:D}", ex);
            throw new DependenciaNoDisponibleException(
                "Tiempo de espera agotado al consultar el detalle de la convocatoria.");
        }
        catch (HttpRequestException ex)
        {
            _logFalloConsulta(_logger, $"convocatoria {convocatoriaId:D}", ex);
            throw new DependenciaNoDisponibleException(
                "Error de comunicación al consultar el detalle de la convocatoria.");
        }
        catch (JsonException ex)
        {
            _logFalloConsulta(_logger, $"convocatoria {convocatoriaId:D}", ex);
            throw new DependenciaNoDisponibleException(
                "Respuesta JSON inválida al consultar el detalle de la convocatoria.");
        }
        catch (ArgumentException ex)
        {
            _logFalloConsulta(_logger, $"convocatoria {convocatoriaId:D}", ex);
            throw new DependenciaNoDisponibleException(
                "Estado o datos inválidos en la respuesta de convocatoria de MS-PRG.");
        }
    }

    private static ConvocatoriaAbiertaInformacion MapearAbierta(ConvocatoriaAbiertaRespuestaDto? dto)
    {
        if (dto is null
            || dto.Id == Guid.Empty
            || dto.ProgramaBecaId == Guid.Empty
            || string.IsNullOrWhiteSpace(dto.Codigo)
            || string.IsNullOrWhiteSpace(dto.Nombre)
            || !Guid.TryParse(dto.PeriodoAcademicoId, out var periodoAcademicoId)
            || periodoAcademicoId == Guid.Empty
            || dto.CriteriosElegibilidad is null)
        {
            throw new DependenciaNoDisponibleException(
                "La respuesta de convocatorias abiertas contiene un elemento inválido.");
        }

        return new ConvocatoriaAbiertaInformacion(
            dto.Id,
            dto.ProgramaBecaId,
            dto.Codigo,
            dto.Nombre,
            periodoAcademicoId,
            dto.FechaApertura,
            dto.FechaCierre,
            dto.FechaLimiteSubsanacionDocumentos,
            dto.FechaInicioEvaluacion,
            dto.FechaCierreEvaluacion,
            dto.RequiereRevisionDocumentalPrevia,
            dto.CuposAsignados,
            MapearCriterios(dto.CriteriosElegibilidad),
            MapearDocumentos(dto.DocumentosRequeridos));
    }

    private static ConvocatoriaInformacion MapearDetalle(
        ConvocatoriaDetalleRespuestaDto dto,
        Guid convocatoriaSolicitadaId)
    {
        if (dto.Id == Guid.Empty
            || dto.Id != convocatoriaSolicitadaId
            || dto.ProgramaBecaId == Guid.Empty
            || string.IsNullOrWhiteSpace(dto.Codigo)
            || string.IsNullOrWhiteSpace(dto.Nombre)
            || string.IsNullOrWhiteSpace(dto.Estado)
            || !Guid.TryParse(dto.PeriodoAcademicoId, out var periodoAcademicoId)
            || periodoAcademicoId == Guid.Empty
            || dto.CriteriosElegibilidad is null)
        {
            throw new DependenciaNoDisponibleException(
                "La respuesta del detalle de convocatoria contiene datos inválidos.");
        }

        var estado = CodigoEnum.DesdeCodigo<EstadoConvocatoria>(dto.Estado);

        return new ConvocatoriaInformacion(
            dto.Id,
            dto.ProgramaBecaId,
            dto.Codigo,
            dto.Nombre,
            periodoAcademicoId,
            estado,
            dto.FechaApertura,
            dto.FechaCierre,
            dto.FechaLimiteSubsanacionDocumentos,
            dto.FechaInicioEvaluacion,
            dto.FechaCierreEvaluacion,
            dto.RequiereRevisionDocumentalPrevia,
            dto.CuposAsignados,
            MapearCriterios(dto.CriteriosElegibilidad),
            MapearDocumentos(dto.DocumentosRequeridos),
            dto.FechaPublicacion,
            dto.FechaCreacion,
            dto.FechaUltimaModificacion);
    }

    private static CriteriosElegibilidadConvocatoria MapearCriterios(CriteriosElegibilidadRespuestaDto dto)
        => new(
            dto.PromedioMinimo,
            dto.EdadMinima,
            dto.EdadMaxima,
            dto.TopeIngresoFamiliar,
            (dto.UniversidadesPermitidasIds ?? []).ToArray(),
            (dto.CarrerasPermitidasIds ?? []).ToArray());

    private static DocumentoRequeridoConvocatoria[] MapearDocumentos(
        IReadOnlyList<DocumentoRequeridoRespuestaDto?>? documentos)
    {
        if (documentos is null || documentos.Count == 0)
        {
            return [];
        }

        var resultado = new DocumentoRequeridoConvocatoria[documentos.Count];
        for (var i = 0; i < documentos.Count; i++)
        {
            var doc = documentos[i];
            if (doc is null
                || doc.Id == Guid.Empty
                || string.IsNullOrWhiteSpace(doc.TipoDocumento)
                || string.IsNullOrWhiteSpace(doc.Nombre))
            {
                throw new DependenciaNoDisponibleException(
                    "La respuesta de convocatoria contiene un documento requerido inválido.");
            }

            resultado[i] = new DocumentoRequeridoConvocatoria(
                doc.Id,
                doc.TipoDocumento,
                doc.Nombre,
                doc.Descripcion,
                doc.Obligatorio,
                (doc.TiposMimePermitidos ?? []).ToArray(),
                doc.TamanioMaximoMb);
        }

        return resultado;
    }

    private bool IntentarResolverUriConsulta(string ruta, out Uri uriConsulta)
    {
        var rutaRelativa = new Uri(ruta, UriKind.Relative);
        var urlBase = _serviciosOptions.Value.Programas.UrlBase;

        if (!string.IsNullOrWhiteSpace(urlBase)
            && Uri.TryCreate(urlBase.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri))
        {
            uriConsulta = new Uri(baseUri, rutaRelativa);
            return true;
        }

        if (_httpClient.BaseAddress is not null)
        {
            uriConsulta = new Uri(_httpClient.BaseAddress, rutaRelativa);
            return true;
        }

        uriConsulta = rutaRelativa;
        return false;
    }

    private sealed record class CriteriosElegibilidadRespuestaDto(
        decimal PromedioMinimo,
        int EdadMinima,
        int EdadMaxima,
        decimal TopeIngresoFamiliar,
        IReadOnlyList<Guid>? UniversidadesPermitidasIds,
        IReadOnlyList<Guid>? CarrerasPermitidasIds);

    private sealed record class DocumentoRequeridoRespuestaDto(
        Guid Id,
        string? TipoDocumento,
        string? Nombre,
        string? Descripcion,
        bool Obligatorio,
        IReadOnlyList<string>? TiposMimePermitidos,
        int TamanioMaximoMb);

    private sealed record class ConvocatoriaAbiertaRespuestaDto(
        Guid Id,
        Guid ProgramaBecaId,
        string? Codigo,
        string? Nombre,
        string? PeriodoAcademicoId,
        DateTimeOffset FechaApertura,
        DateTimeOffset FechaCierre,
        DateTimeOffset FechaLimiteSubsanacionDocumentos,
        DateTimeOffset FechaInicioEvaluacion,
        DateTimeOffset FechaCierreEvaluacion,
        bool RequiereRevisionDocumentalPrevia,
        int CuposAsignados,
        CriteriosElegibilidadRespuestaDto? CriteriosElegibilidad,
        IReadOnlyList<DocumentoRequeridoRespuestaDto?>? DocumentosRequeridos);

    private sealed record class ConvocatoriaDetalleRespuestaDto(
        Guid Id,
        Guid ProgramaBecaId,
        string? Codigo,
        string? Nombre,
        string? PeriodoAcademicoId,
        string? Estado,
        DateTimeOffset FechaApertura,
        DateTimeOffset FechaCierre,
        DateTimeOffset FechaLimiteSubsanacionDocumentos,
        DateTimeOffset FechaInicioEvaluacion,
        DateTimeOffset FechaCierreEvaluacion,
        bool RequiereRevisionDocumentalPrevia,
        int CuposAsignados,
        CriteriosElegibilidadRespuestaDto? CriteriosElegibilidad,
        IReadOnlyList<DocumentoRequeridoRespuestaDto?>? DocumentosRequeridos,
        DateTimeOffset? FechaPublicacion,
        DateTimeOffset FechaCreacion,
        DateTimeOffset FechaUltimaModificacion);
}
