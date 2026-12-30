using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Domain.Ports;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

public sealed class PeriodosAcademicosClient : IPeriodosAcademicosClient
{
    private readonly HttpClient _cliente;
    private readonly bool _porIdConfirmado;
    private readonly ICorrelacionContexto _correlacion;

    public PeriodosAcademicosClient(
        HttpClient cliente,
        ICorrelacionContexto correlacion, bool porIdConfirmado = false)
    {
        _porIdConfirmado = porIdConfirmado;
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public Task<ResultadoPeriodoAcademico> ObtenerActualAsync(
        CancellationToken cancellationToken = default)
        => ConsultarAsync(null, cancellationToken);

    public async Task<ResultadoPeriodoAcademico> ObtenerPorIdAsync(Guid periodoId,
        CancellationToken cancellationToken = default)
    {
        if (!_porIdConfirmado || periodoId == Guid.Empty)
            throw new DependenciaNoDisponibleException("MS-PLT: periodo por identificador");
        try
        {
            return await ConsultarAsync(periodoId, cancellationToken);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && error is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            throw new DependenciaNoDisponibleException("MS-PLT: periodo por identificador", error);
        }
    }

    private async Task<ResultadoPeriodoAcademico> ConsultarAsync(
        Guid? periodoId, CancellationToken cancellationToken)
    {
        using var solicitud = SolicitudIntegracion.Crear(
            HttpMethod.Get,
            periodoId is null ? "internal/v1/periodos-academicos/actual"
                : $"internal/v1/periodos-academicos/{periodoId}",
            _correlacion);

        using var respuesta = await _cliente.SendAsync(
            solicitud,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!respuesta.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"MS-PLT respondió {(int)respuesta.StatusCode} al consultar el periodo académico.",
                inner: null,
                respuesta.StatusCode);
        }

        var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(
            respuesta,
            cancellationToken);

        RespuestaPeriodoActual? periodo;

        try
        {
            periodo = JsonSerializer.Deserialize<RespuestaPeriodoActual>(
                cuerpo,
                SolicitudIntegracion.OpcionesJson);
        }
        catch (JsonException excepcion)
        {
            throw new HttpRequestException(
                "MS-PLT devolvió un periodo académico inválido.",
                excepcion,
                respuesta.StatusCode);
        }

        if (periodo is null
            || periodo.PeriodoAcademicoId == Guid.Empty
            || string.IsNullOrWhiteSpace(periodo.Codigo)
            || string.IsNullOrWhiteSpace(periodo.Nombre)
            || periodo.OrdenSecuencia <= 0
            || periodo.FechaInicio == default
            || periodo.FechaFin < periodo.FechaInicio
            || periodo.EsActual is null
            || (periodoId is null
                ? periodo.EsActual != true || !ResultadoPeriodoAcademico.EsEstadoVigente(periodo.Estado)
                : periodo.Id != periodoId || periodo.PeriodoAcademicoId != periodoId
                    || periodo.FechaFin <= periodo.FechaInicio
                    || periodo.Estado is not ("PROGRAMADO" or "VIGENTE" or "FINALIZADO")
                    || periodo.EsActual != (periodo.Estado == "VIGENTE")))
        {
            throw new HttpRequestException(
                "MS-PLT no devolvió un periodo académico coherente y completo.",
                inner: null,
                respuesta.StatusCode);
        }

        return new ResultadoPeriodoAcademico(
            periodo.PeriodoAcademicoId,
            periodo.Codigo,
            periodo.Nombre,
            periodo.OrdenSecuencia,
            periodo.FechaInicio,
            periodo.FechaFin,
            periodo.Estado,
            periodo.EsActual.Value);
    }

    private sealed record RespuestaPeriodoActual
    {
        [JsonPropertyName("periodoAcademicoId")]
        public Guid PeriodoAcademicoId { get; init; }

        [JsonPropertyName("codigo")]
        public string Codigo { get; init; } = string.Empty;

        [JsonPropertyName("nombre")]
        public string Nombre { get; init; } = string.Empty;

        [JsonPropertyName("ordenSecuencia")]
        public int OrdenSecuencia { get; init; }

        [JsonPropertyName("fechaInicio")]
        public DateOnly FechaInicio { get; init; }

        [JsonPropertyName("fechaFin")]
        public DateOnly FechaFin { get; init; }

        [JsonPropertyName("estado")]
        public string Estado { get; init; } = string.Empty;

        [JsonPropertyName("esActual")]
        public bool? EsActual { get; init; }

        public Guid? Id { get; init; }
    }
}
