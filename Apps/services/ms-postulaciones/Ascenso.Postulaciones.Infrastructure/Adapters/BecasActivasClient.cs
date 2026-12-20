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
/// Cliente HTTP fail-closed para consultar las becas activas de un postulante en MS-BEC.
/// </summary>
public sealed class BecasActivasClient : IBecasActivasClient
{
    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    private static readonly Action<ILogger, Guid, Exception?> _logFalloConsulta =
        LoggerMessage.Define<Guid>(
            LogLevel.Warning,
            new EventId(1, nameof(BecasActivasClient)),
            "No fue posible consultar las becas activas del postulante {PostulanteId} desde MS-BEC.");

    private readonly HttpClient _httpClient;
    private readonly IOptions<ServiciosExternosOptions> _serviciosOptions;
    private readonly ILogger<BecasActivasClient> _logger;

    public BecasActivasClient(
        HttpClient httpClient,
        IOptions<ServiciosExternosOptions> serviciosOptions,
        ILogger<BecasActivasClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _serviciosOptions = serviciosOptions ?? throw new ArgumentNullException(nameof(serviciosOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<BecaActivaInformacion>> ConsultarActivasAsync(
        Guid postulanteId,
        Guid periodoAcademicoId,
        CancellationToken cancellationToken = default)
    {
        if (postulanteId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del postulante es obligatorio.",
                nameof(postulanteId));
        }

        if (periodoAcademicoId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del periodo académico es obligatorio.",
                nameof(periodoAcademicoId));
        }

        var rutaRelativa =
            $"internal/v1/becas/activas?postulanteId={postulanteId:D}&periodoId={periodoAcademicoId:D}";

        if (!IntentarResolverUriConsulta(rutaRelativa, out var uriConsulta))
        {
            throw new DependenciaNoDisponibleException(
                "El servicio de becas (MS-BEC) no está configurado.");
        }

        try
        {
            using var respuesta = await _httpClient.GetAsync(uriConsulta, cancellationToken);

            if (!respuesta.IsSuccessStatusCode)
            {
                _logFalloConsulta(_logger, postulanteId, null);
                throw new DependenciaNoDisponibleException(
                    $"El servicio de becas respondió con código {(int)respuesta.StatusCode}.");
            }

            var lista = await respuesta.Content
                .ReadFromJsonAsync<IReadOnlyList<BecaActivaRespuestaDto?>>(_opcionesJson, cancellationToken);

            if (lista is null)
            {
                _logFalloConsulta(_logger, postulanteId, null);
                throw new DependenciaNoDisponibleException(
                    "La respuesta de becas activas de MS-BEC es inválida.");
            }

            return lista.Select(MapearBeca).ToArray();
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(
                "La consulta de becas activas en MS-BEC fue cancelada.",
                ex,
                cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            _logFalloConsulta(_logger, postulanteId, ex);
            throw new DependenciaNoDisponibleException(
                "Tiempo de espera agotado al consultar las becas activas en MS-BEC.");
        }
        catch (HttpRequestException ex)
        {
            _logFalloConsulta(_logger, postulanteId, ex);
            throw new DependenciaNoDisponibleException(
                "Error de comunicación al consultar las becas activas en MS-BEC.");
        }
        catch (JsonException ex)
        {
            _logFalloConsulta(_logger, postulanteId, ex);
            throw new DependenciaNoDisponibleException(
                "Respuesta JSON inválida al consultar las becas activas en MS-BEC.");
        }
        catch (ArgumentException ex)
        {
            _logFalloConsulta(_logger, postulanteId, ex);
            throw new DependenciaNoDisponibleException(
                "Datos o modalidad de cobertura inválidos en la respuesta de MS-BEC.");
        }
    }

    private static BecaActivaInformacion MapearBeca(BecaActivaRespuestaDto? dto)
    {
        if (dto is null
            || dto.BecaId == Guid.Empty
            || dto.ProgramaBecaId == Guid.Empty
            || dto.PeriodoAcademicoId == Guid.Empty
            || string.IsNullOrWhiteSpace(dto.Estado)
            || string.IsNullOrWhiteSpace(dto.ModalidadCobertura))
        {
            throw new DependenciaNoDisponibleException(
                "La respuesta de becas activas de MS-BEC contiene un elemento inválido.");
        }

        var modalidad = CodigoEnum.DesdeCodigo<ModalidadCobertura>(dto.ModalidadCobertura);

        return new BecaActivaInformacion(
            dto.BecaId,
            dto.ProgramaBecaId,
            dto.PeriodoAcademicoId,
            dto.Estado,
            modalidad,
            dto.PermiteAcumulacion);
    }

    private bool IntentarResolverUriConsulta(string ruta, out Uri uriConsulta)
    {
        var rutaRelativa = new Uri(ruta, UriKind.Relative);
        var urlBase = _serviciosOptions.Value.Becas.UrlBase;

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

    private sealed record class BecaActivaRespuestaDto(
        Guid BecaId,
        Guid ProgramaBecaId,
        Guid PeriodoAcademicoId,
        string? Estado,
        string? ModalidadCobertura,
        bool PermiteAcumulacion);
}
