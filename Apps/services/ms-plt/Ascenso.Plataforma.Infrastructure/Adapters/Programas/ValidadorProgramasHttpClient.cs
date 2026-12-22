using System.Net;
using System.Net.Http.Headers;
using Ascenso.Plataforma.Domain.Excepciones;
using Ascenso.Plataforma.Domain.Interfaces;
using Ascenso.Plataforma.Infrastructure.Adapters.Seguridad;
using Microsoft.Extensions.Logging;

namespace Ascenso.Plataforma.Infrastructure.Adapters.Programas;

/// <summary>
/// Consulta el endpoint interno <c>GET /internal/v1/programas/{id}/disponibilidad</c> en <c>MS-PRG</c>
/// con política fail-closed (<c>503</c>) si no responde o retorna error inesperado, y <c>400 PROGRAMA_NO_ENCONTRADO</c> en <c>404</c>.
/// </summary>
internal sealed partial class ValidadorProgramasHttpClient : IValidadorProgramasClient
{
    private readonly HttpClient _httpClient;
    private readonly OpcionesProgramasExternos _opciones;
    private readonly ProveedorServiceTokenPlataforma? _proveedorServiceToken;
    private readonly ILogger<ValidadorProgramasHttpClient> _logger;

    public ValidadorProgramasHttpClient(
        HttpClient httpClient,
        OpcionesProgramasExternos opciones,
        ProveedorServiceTokenPlataforma? proveedorServiceToken,
        ILogger<ValidadorProgramasHttpClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        _httpClient = httpClient;
        _opciones = opciones;
        _proveedorServiceToken = proveedorServiceToken;
        _logger = logger;
    }

    public async Task ValidarExistenciaProgramasAsync(
        IReadOnlyCollection<Guid> programaIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(programaIds);

        var distintos = programaIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();

        if (distintos.Length == 0)
        {
            return;
        }

        var faltantes = new List<Guid>();

        foreach (var programaId in distintos)
        {
            try
            {
                using var peticion = new HttpRequestMessage(
                    HttpMethod.Get,
                    $"internal/v1/programas/{programaId}/disponibilidad");

                if (_opciones.UsaServiceToken)
                {
                    if (_proveedorServiceToken is null)
                    {
                        throw new DependenciaNoDisponibleException(
                            "El proveedor de Service Token de Keycloak no está configurado para MS-PRG.");
                    }

                    var token = await _proveedorServiceToken.ObtenerTokenAsync(ct);
                    peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }

                using var respuesta = await _httpClient.SendAsync(peticion, ct);

                if (respuesta.StatusCode == HttpStatusCode.Unauthorized && _opciones.UsaServiceToken)
                {
                    _proveedorServiceToken?.Invalidar();
                    throw new DependenciaNoDisponibleException(
                        $"MS-PRG rechazó el Service Token (HTTP 401) al validar el programa '{programaId}'.");
                }

                if (respuesta.StatusCode == HttpStatusCode.NotFound)
                {
                    faltantes.Add(programaId);
                    continue;
                }

                if (!respuesta.IsSuccessStatusCode)
                {
                    throw new DependenciaNoDisponibleException(
                        $"MS-PRG respondió con HTTP {(int)respuesta.StatusCode} al validar el programa '{programaId}'.");
                }
            }
            catch (DependenciaNoDisponibleException)
            {
                throw;
            }
            catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
            {
                LogTimeoutPrograma(_logger, programaId, ex);
                throw new DependenciaNoDisponibleException(
                    "MS-PRG no respondió dentro del tiempo límite al validar programas asignados.");
            }
            catch (HttpRequestException ex)
            {
                LogErrorPrograma(_logger, programaId, ex);
                throw new DependenciaNoDisponibleException(
                    "No fue posible comunicarse con MS-PRG para validar los programas asignados.");
            }
        }

        if (faltantes.Count > 0)
        {
            throw new ProgramaNoEncontradoException(faltantes);
        }
    }

    [LoggerMessage(
        EventId = 3741,
        Level = LogLevel.Error,
        Message = "Tiempo de espera agotado al consultar disponibilidad del programa {ProgramaId} en MS-PRG.")]
    private static partial void LogTimeoutPrograma(ILogger logger, Guid programaId, Exception excepcion);

    [LoggerMessage(
        EventId = 3742,
        Level = LogLevel.Error,
        Message = "Error HTTP al consultar disponibilidad del programa {ProgramaId} en MS-PRG.")]
    private static partial void LogErrorPrograma(ILogger logger, Guid programaId, Exception excepcion);
}
