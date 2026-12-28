using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Pausas.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Consulta la política oficial de pausa sin conservar una copia local.</summary>
public sealed class PoliticaPausaProgramaClient : IConfiguracionPausaPrograma
{
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;

    public PoliticaPausaProgramaClient(HttpClient cliente, ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<ConfiguracionPausaPrograma?> ObtenerAsync(Guid programaBecaId,
        Guid periodoAcademicoId, CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoAcademicoId == Guid.Empty)
            throw new ArgumentException("El programa y el periodo son obligatorios.");

        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/politica-pausa?periodoId={periodoAcademicoId}",
            _correlacion);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _cliente.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DependenciaNoDisponibleException("MS-PRG", excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
            {
                var cuerpoError = await SolicitudIntegracion.LeerCuerpoAsync(
                    respuesta, cancellationToken);
                var codigo = LeerCodigoError(cuerpoError);
                throw new PoliticaPausaNoDisponibleException(
                    programaBecaId,
                    codigo,
                    $"MS-PRG no dispone de una política de pausas para el programa y periodo solicitados ({codigo}).");
            }
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw new DependenciaNoDisponibleException("MS-PRG",
                    new HttpRequestException($"MS-PRG respondió {(int)respuesta.StatusCode}.",
                        null, respuesta.StatusCode));

            var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta, cancellationToken);
            PoliticaPausaRespuesta? politica;
            try
            {
                politica = JsonSerializer.Deserialize<PoliticaPausaRespuesta>(
                    cuerpo, SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException)
            {
                throw ConfiguracionInvalida(programaBecaId);
            }

            if (politica is null || politica.ProgramaBecaId != programaBecaId
                || politica.PeriodoAcademicoId != periodoAcademicoId
                || politica.DuracionMaximaPausaPeriodos is null
                || politica.DuracionMaximaPausaPeriodos < 0
                || !string.Equals(politica.Estado, "ACTIVO", StringComparison.OrdinalIgnoreCase))
                throw ConfiguracionInvalida(programaBecaId);

            return new ConfiguracionPausaPrograma(politica.DuracionMaximaPausaPeriodos.Value);
        }
    }

    private static ConfiguracionProgramaNoDisponibleException ConfiguracionInvalida(Guid programaBecaId)
        => new(programaBecaId, "MS-PRG no devolvió una política de pausas vigente y completa.");

    private static string LeerCodigoError(string cuerpo)
    {
        if (!string.IsNullOrWhiteSpace(cuerpo))
        {
            try
            {
                using var documento = JsonDocument.Parse(cuerpo);
                if (documento.RootElement.ValueKind == JsonValueKind.Object
                    && documento.RootElement.TryGetProperty("codigo", out var codigo)
                    && codigo.ValueKind == JsonValueKind.String
                    && codigo.GetString() is "PROGRAMA_BECA_NO_ENCONTRADO"
                        or "PROGRAMA_BECA_INACTIVO" or "POLITICA_PAUSA_NO_ENCONTRADA"
                        or "SOLICITUD_INVALIDA")
                {
                    if (codigo.GetString() == "POLITICA_PAUSA_NO_ENCONTRADA"
                        && documento.RootElement.TryGetProperty("causa", out var causa)
                        && causa.ValueKind == JsonValueKind.String
                        && causa.GetString() is "CALENDARIO_ACADEMICO_NO_ENCONTRADO" or "POLITICA_PAUSA_NO_CONFIGURADA")
                        return causa.GetString()!;
                    return codigo.GetString()!;
                }
            }
            catch (JsonException)
            {
                // Se usa el código seguro por defecto y se falla cerrado.
            }
        }

        return "POLITICA_PAUSA_NO_ENCONTRADA";
    }

    private sealed record PoliticaPausaRespuesta(Guid? ProgramaBecaId,
        Guid? PeriodoAcademicoId, int? DuracionMaximaPausaPeriodos, string? Estado);
}
