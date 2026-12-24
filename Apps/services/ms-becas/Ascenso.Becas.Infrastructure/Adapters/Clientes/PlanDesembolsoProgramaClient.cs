using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Otorgamiento.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>Consulta el plan oficial de cuotas, sujeto a acuerdo del contrato con MS-PRG.</summary>
public sealed class PlanDesembolsoProgramaClient : IPlanDesembolsoPrograma
{
    private readonly HttpClient _cliente;
    private readonly HttpClient _plataforma;
    private readonly ICorrelacionContexto _correlacion;

    public PlanDesembolsoProgramaClient(HttpClient cliente, HttpClient plataforma,
        ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _plataforma = plataforma ?? throw new ArgumentNullException(nameof(plataforma));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<PlanDesembolsoPrograma?> ObtenerAsync(Guid programaBecaId,
        Guid periodoAcademicoId, CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoAcademicoId == Guid.Empty)
            throw new ArgumentException("El programa y el periodo son obligatorios.");

        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/plan-desembolsos",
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
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw Invalido();

            RespuestaPlan? plan;
            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                plan = JsonSerializer.Deserialize<RespuestaPlan>(cuerpo,
                    SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException excepcion)
            {
                throw Invalido(excepcion);
            }
            catch (HttpRequestException excepcion)
            {
                throw Invalido(excepcion);
            }
            catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
            {
                throw Invalido(excepcion);
            }

            if (plan is null || plan.ProgramaBecaId != programaBecaId
                || plan.PeriodoAcademicoId != periodoAcademicoId
                || plan.FechaInicio is null || plan.FechaFin is null
                || plan.FechaInicio == default(DateOnly)
                || plan.FechaFin < plan.FechaInicio
                || plan.Cuotas is null || plan.Cuotas.Count == 0)
                throw Invalido();

            var frecuencia = plan.Frecuencia switch
            {
                "MENSUAL" => FrecuenciaDesembolso.Mensual,
                "SEMESTRAL" => FrecuenciaDesembolso.Semestral,
                _ => throw Invalido()
            };
            var destinatario = plan.Destinatario switch
            {
                "BECARIO" => DestinatarioPago.Becario,
                "INSTITUCION" => DestinatarioPago.Institucion,
                _ => throw Invalido()
            };

            var cuotas = new List<CuotaProgramada>(plan.Cuotas.Count);
            DateOnly? fechaAnterior = null;
            for (var indice = 0; indice < plan.Cuotas.Count; indice++)
            {
                var cuota = plan.Cuotas[indice];
                if (cuota is null || cuota.NumeroCuota != indice + 1
                    || cuota.FechaProgramada is null
                    || cuota.FechaProgramada < plan.FechaInicio
                    || cuota.FechaProgramada > plan.FechaFin
                    || fechaAnterior > cuota.FechaProgramada
                    || cuota.Monto is null || cuota.Monto <= 0m
                    || decimal.Round(cuota.Monto.Value, 2) != cuota.Monto.Value)
                    throw Invalido();

                fechaAnterior = cuota.FechaProgramada;
                cuotas.Add(new CuotaProgramada(cuota.NumeroCuota!.Value,
                    cuota.FechaProgramada.Value, cuota.Monto.Value));
            }

            await ValidarPeriodoInstitucionalAsync(periodoAcademicoId,
                plan.FechaInicio.Value, plan.FechaFin.Value, cancellationToken);

            return new PlanDesembolsoPrograma(programaBecaId, periodoAcademicoId,
                frecuencia, destinatario, plan.FechaInicio.Value,
                plan.FechaFin.Value, cuotas);
        }
    }

    private static DependenciaNoDisponibleException Invalido(Exception? causa = null)
        => new("MS-PRG: plan de desembolsos", causa);

    private async Task ValidarPeriodoInstitucionalAsync(Guid periodoAcademicoId,
        DateOnly inicioPlan, DateOnly finPlan, CancellationToken cancellationToken)
    {
        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/periodos-academicos/{periodoAcademicoId}", _correlacion);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _plataforma.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw PeriodoInvalido(excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw PeriodoInvalido(excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw PeriodoInvalido();

            RespuestaPeriodo? periodo;
            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                periodo = JsonSerializer.Deserialize<RespuestaPeriodo>(cuerpo,
                    SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException excepcion)
            {
                throw PeriodoInvalido(excepcion);
            }
            catch (HttpRequestException excepcion)
            {
                throw PeriodoInvalido(excepcion);
            }
            catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
            {
                throw PeriodoInvalido(excepcion);
            }

            if (periodo is null || periodo.PeriodoAcademicoId != periodoAcademicoId
                || periodo.FechaInicio is null || periodo.FechaFin is null
                || periodo.FechaInicio == default(DateOnly)
                || periodo.FechaFin < periodo.FechaInicio
                || inicioPlan < periodo.FechaInicio || finPlan > periodo.FechaFin)
                throw PeriodoInvalido();
        }
    }

    private static DependenciaNoDisponibleException PeriodoInvalido(Exception? causa = null)
        => new("MS-PLT: periodo académico", causa);

    private sealed record RespuestaPlan(Guid? ProgramaBecaId, Guid? PeriodoAcademicoId,
        string? Frecuencia, string? Destinatario, DateOnly? FechaInicio,
        DateOnly? FechaFin, List<RespuestaCuota?>? Cuotas);

    private sealed record RespuestaCuota(int? NumeroCuota,
        DateOnly? FechaProgramada, decimal? Monto);

    private sealed record RespuestaPeriodo(Guid? PeriodoAcademicoId,
        DateOnly? FechaInicio, DateOnly? FechaFin);
}
