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
/// Cliente HTTP fail-closed para consultar la política de cobertura y acumulación
/// de un programa de becas en MS-PRG.
/// </summary>
public sealed class ProgramasClient : IProgramasClient
{
    private static readonly JsonSerializerOptions _opcionesJson = new(JsonSerializerDefaults.Web);

    private static readonly Action<ILogger, Guid, Exception?> _logFalloConsulta =
        LoggerMessage.Define<Guid>(
            LogLevel.Warning,
            new EventId(1, nameof(ProgramasClient)),
            "No fue posible consultar la política del programa de becas {ProgramaBecaId} desde MS-PRG.");

    private readonly HttpClient _httpClient;
    private readonly IOptions<ServiciosExternosOptions> _serviciosOptions;
    private readonly ILogger<ProgramasClient> _logger;

    public ProgramasClient(
        HttpClient httpClient,
        IOptions<ServiciosExternosOptions> serviciosOptions,
        ILogger<ProgramasClient> logger)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _serviciosOptions = serviciosOptions ?? throw new ArgumentNullException(nameof(serviciosOptions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ProgramaBecaPolitica?> ObtenerPoliticaPorIdAsync(
        Guid programaBecaId,
        CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty)
        {
            throw new ArgumentException(
                "El identificador del programa de becas es obligatorio.",
                nameof(programaBecaId));
        }

        var rutaRelativa = $"api/v1/programas/{programaBecaId:D}";

        if (!IntentarResolverUriConsulta(rutaRelativa, out var uriConsulta))
        {
            throw new DependenciaNoDisponibleException(
                "El servicio de programas no está configurado.");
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
                _logFalloConsulta(_logger, programaBecaId, null);
                throw new DependenciaNoDisponibleException(
                    $"El servicio de programas respondió con código {(int)respuesta.StatusCode}.");
            }

            var dto = await respuesta.Content
                .ReadFromJsonAsync<ProgramaBecaRespuestaDto>(_opcionesJson, cancellationToken);

            if (dto is null
                || dto.Id == Guid.Empty
                || dto.Id != programaBecaId
                || dto.PoliticaCobertura is null
                || string.IsNullOrWhiteSpace(dto.PoliticaCobertura.Modalidad))
            {
                _logFalloConsulta(_logger, programaBecaId, null);
                throw new DependenciaNoDisponibleException(
                    "La respuesta del programa de becas de MS-PRG es inválida.");
            }

            var modalidad = CodigoEnum.DesdeCodigo<ModalidadCobertura>(dto.PoliticaCobertura.Modalidad);

            return new ProgramaBecaPolitica(
                dto.Id,
                modalidad,
                dto.PermiteAcumulacion);
        }
        catch (DependenciaNoDisponibleException)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(
                "La consulta de política del programa de becas fue cancelada.",
                ex,
                cancellationToken);
        }
        catch (OperationCanceledException ex)
        {
            _logFalloConsulta(_logger, programaBecaId, ex);
            throw new DependenciaNoDisponibleException(
                "Tiempo de espera agotado al consultar el programa de becas en MS-PRG.");
        }
        catch (HttpRequestException ex)
        {
            _logFalloConsulta(_logger, programaBecaId, ex);
            throw new DependenciaNoDisponibleException(
                "Error de comunicación al consultar el programa de becas en MS-PRG.");
        }
        catch (JsonException ex)
        {
            _logFalloConsulta(_logger, programaBecaId, ex);
            throw new DependenciaNoDisponibleException(
                "Respuesta JSON inválida al consultar el programa de becas en MS-PRG.");
        }
        catch (ArgumentException ex)
        {
            _logFalloConsulta(_logger, programaBecaId, ex);
            throw new DependenciaNoDisponibleException(
                "Modalidad de cobertura o datos inválidos en la respuesta de MS-PRG.");
        }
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

    private sealed record class PoliticaCoberturaRespuestaDto(string? Modalidad);

    private sealed record class ProgramaBecaRespuestaDto(
        Guid Id,
        PoliticaCoberturaRespuestaDto? PoliticaCobertura,
        bool PermiteAcumulacion);
}
