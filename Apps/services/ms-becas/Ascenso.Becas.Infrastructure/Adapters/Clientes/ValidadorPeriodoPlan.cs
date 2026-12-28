using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Comprueba en MS-PLT el periodo de un plan inicial o de renovación.</summary>
internal static class ValidadorPeriodoPlan
{
    public static async Task ValidarAsync(HttpClient plataforma, ICorrelacionContexto correlacion,
        Guid periodoId, DateOnly inicioPlan, DateOnly finPlan, CancellationToken cancellationToken)
    {
        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/periodos-academicos/{periodoId}", correlacion);
        try
        {
            using var respuesta = await plataforma.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw PeriodoInvalido();

            var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta, cancellationToken);
            var periodo = JsonSerializer.Deserialize<RespuestaPeriodo>(cuerpo,
                SolicitudIntegracion.OpcionesJson);
            if (periodo is null || periodo.Id != periodoId || periodo.PeriodoAcademicoId != periodoId
                || periodo.FechaInicio is null || periodo.FechaFin is null
                || periodo.FechaInicio == default(DateOnly)
                || periodo.FechaFin <= periodo.FechaInicio
                || inicioPlan < periodo.FechaInicio || finPlan > periodo.FechaFin)
                throw PeriodoInvalido();
        }
        catch (Exception error) when (error is JsonException or HttpRequestException)
        {
            throw PeriodoInvalido(error);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw PeriodoInvalido(error);
        }
    }

    private static DependenciaNoDisponibleException PeriodoInvalido(Exception? causa = null)
        => new("MS-PLT: periodo académico", causa);

    private sealed record RespuestaPeriodo(Guid? Id, Guid? PeriodoAcademicoId,
        DateOnly? FechaInicio, DateOnly? FechaFin);
}
