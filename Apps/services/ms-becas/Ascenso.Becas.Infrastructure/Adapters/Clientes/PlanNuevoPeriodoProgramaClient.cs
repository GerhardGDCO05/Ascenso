using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Renovacion.Puertos;
using Ascenso.Becas.Domain.Desembolsos.Datos;
using Ascenso.Becas.Domain.Enums;
using Ascenso.Becas.Domain.Otorgamiento.Servicios;
using Ascenso.Becas.Domain.ValueObjects;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>
/// Plan oficial propuesto para la sucesora. Requiere contratos confirmados
/// de MS-PRG y del periodo por ID de MS-PLT antes de registrarse en DI.
/// </summary>
public sealed class PlanNuevoPeriodoProgramaClient : IPlanNuevoPeriodoPrograma
{
    private readonly HttpClient _programas;
    private readonly HttpClient _plataforma;
    private readonly ICorrelacionContexto _correlacion;

    public PlanNuevoPeriodoProgramaClient(HttpClient programas, HttpClient plataforma,
        ICorrelacionContexto correlacion)
    {
        _programas = programas ?? throw new ArgumentNullException(nameof(programas));
        _plataforma = plataforma ?? throw new ArgumentNullException(nameof(plataforma));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<PlanNuevoPeriodo?> ObtenerAsync(Guid programaBecaId,
        Guid periodoSolicitadoId, CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoSolicitadoId == Guid.Empty)
            throw new ArgumentException("El programa y el periodo son obligatorios.");

        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoSolicitadoId}/plan-renovacion",
            _correlacion);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _programas.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException error)
        {
            throw PlanInvalido(error);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw PlanInvalido(error);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return null;
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw PlanInvalido();

            RespuestaPlan? datos;
            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                datos = JsonSerializer.Deserialize<RespuestaPlan>(cuerpo,
                    SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException error)
            {
                throw PlanInvalido(error);
            }
            catch (HttpRequestException error)
            {
                throw PlanInvalido(error);
            }
            catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
            {
                throw PlanInvalido(error);
            }

            var plan = ValidarYCrear(datos, programaBecaId, periodoSolicitadoId);
            await ValidarPeriodoInstitucionalAsync(periodoSolicitadoId,
                plan.FechaInicio, plan.FechaFin, cancellationToken);
            return plan;
        }
    }

    private static PlanNuevoPeriodo ValidarYCrear(RespuestaPlan? datos,
        Guid programaId, Guid periodoId)
    {
        if (datos is null || datos.ProgramaBecaId != programaId
            || datos.PeriodoAcademicoId != periodoId
            || string.IsNullOrWhiteSpace(datos.NombrePrograma)
            || datos.NombrePrograma.Trim().Length > 200
            || datos.PermiteAcumulacion is null
            || datos.RequiereCompromisoFirmado is null
            || datos.RequiereNuevaFirma is null
            || datos.RequiereNuevaFirma == true
                && datos.RequiereCompromisoFirmado != true
            || datos.RequiereCompromisoFirmado == true
                && string.IsNullOrWhiteSpace(datos.UrlPlantillaCompromiso)
            || datos.UrlPlantillaCompromiso?.Length > 2048
            || datos.CostoMatricula is null
            || datos.CostoMatricula.CostoMatriculaReferenciaId is null
            || datos.CostoMatricula.CostoMatriculaReferenciaId == Guid.Empty
            || datos.CostoMatricula.PeriodoAcademicoId != periodoId
            || datos.CostoMatricula.MontoReferenciaMatricula is null or <= 0m
            || decimal.Round(datos.CostoMatricula.MontoReferenciaMatricula.Value, 2)
                != datos.CostoMatricula.MontoReferenciaMatricula.Value
            || datos.CostoMatricula.NumeroVersion is null or <= 0
            || datos.CostoMatricula.FechaVigenciaDesde is null
            || datos.CostoMatricula.FechaVigenciaDesde == default(DateOnly)
            || datos.CostoMatricula.FechaVigenciaHasta is DateOnly finVigencia
                && finVigencia < datos.CostoMatricula.FechaVigenciaDesde
            || !string.Equals(datos.CostoMatricula.Moneda, "USD",
                StringComparison.OrdinalIgnoreCase)
            || !string.Equals(datos.CostoMatricula.Estado, "VIGENTE",
                StringComparison.OrdinalIgnoreCase)
            || datos.PoliticaCobertura is null
            || datos.CondicionesPermanencia is null
            || datos.FechaInicio is null
            || datos.FechaInicio == default(DateOnly)
            || datos.FechaFin is null
            || datos.FechaFin < datos.FechaInicio
            || datos.Cuotas is null || datos.Cuotas.Count == 0)
            throw PlanInvalido();

        var modalidad = datos.PoliticaCobertura.Modalidad switch
        {
            "TOTAL" => TipoCobertura.Total,
            "PARCIAL" => TipoCobertura.Parcial,
            "MONTO_FIJO" => TipoCobertura.MontoFijo,
            _ => throw PlanInvalido()
        };
        var consecuencia = datos.CondicionesPermanencia.ConsecuenciaIncumplimiento switch
        {
            "LLAMADO_ATENCION" => ConsecuenciaPermanencia.LlamadoAtencion,
            "SUSPENSION" => ConsecuenciaPermanencia.Suspension,
            "REVOCACION" => ConsecuenciaPermanencia.Revocacion,
            _ => throw PlanInvalido()
        };
        var frecuencia = datos.Frecuencia switch
        {
            "MENSUAL" => FrecuenciaDesembolso.Mensual,
            "SEMESTRAL" => FrecuenciaDesembolso.Semestral,
            _ => throw PlanInvalido()
        };
        var destinatario = datos.Destinatario switch
        {
            "BECARIO" => DestinatarioPago.Becario,
            "INSTITUCION" => DestinatarioPago.Institucion,
            _ => throw PlanInvalido()
        };

        if (datos.PoliticaCobertura.PorcentajeCobertura is null
            || datos.PoliticaCobertura.MontoFijoPeriodo is null
            || datos.CondicionesPermanencia.PromedioMinimoRenovacion is null
            || datos.CondicionesPermanencia.MateriasMinimasAprobadas is null
            || datos.CondicionesPermanencia.MaximoMateriasReprobadas is null
            || datos.CondicionesPermanencia.HorasServicioPorPeriodo is null)
            throw PlanInvalido();

        try
        {
            var cobertura = new PoliticaCobertura(modalidad,
                datos.PoliticaCobertura.PorcentajeCobertura.Value,
                datos.PoliticaCobertura.MontoFijoPeriodo.Value,
                datos.PoliticaCobertura.Moneda ?? string.Empty);
            var condiciones = new CondicionesPermanencia(
                datos.CondicionesPermanencia.PromedioMinimoRenovacion.Value,
                datos.CondicionesPermanencia.MateriasMinimasAprobadas.Value,
                datos.CondicionesPermanencia.MaximoMateriasReprobadas.Value,
                datos.CondicionesPermanencia.HorasServicioPorPeriodo.Value,
                consecuencia);
            var monto = CalculadoraMontoOferta.CalcularMontoPorPeriodo(cobertura,
                datos.CostoMatricula.MontoReferenciaMatricula.Value);
            if (monto <= 0m)
                throw PlanInvalido();

            var cuotas = new List<CuotaProgramada>(datos.Cuotas.Count);
            DateOnly? anterior = null;
            for (var indice = 0; indice < datos.Cuotas.Count; indice++)
            {
                var cuota = datos.Cuotas[indice];
                if (cuota is null || cuota.NumeroCuota != indice + 1
                    || cuota.FechaProgramada is null
                    || cuota.FechaProgramada < datos.FechaInicio
                    || cuota.FechaProgramada > datos.FechaFin
                    || anterior > cuota.FechaProgramada
                    || cuota.Monto is null or <= 0m
                    || decimal.Round(cuota.Monto.Value, 2) != cuota.Monto.Value)
                    throw PlanInvalido();
                anterior = cuota.FechaProgramada;
                cuotas.Add(new CuotaProgramada(cuota.NumeroCuota.Value,
                    cuota.FechaProgramada.Value, cuota.Monto.Value));
            }
            if (cuotas.Sum(cuota => cuota.Monto) != monto)
                throw PlanInvalido();

            return new PlanNuevoPeriodo(programaId, periodoId,
                datos.CostoMatricula.CostoMatriculaReferenciaId.Value,
                datos.CostoMatricula.MontoReferenciaMatricula.Value,
                cobertura, condiciones,
                datos.RequiereCompromisoFirmado.Value,
                datos.RequiereNuevaFirma.Value,
                datos.UrlPlantillaCompromiso,
                frecuencia, destinatario,
                datos.FechaInicio.Value, datos.FechaFin.Value,
                cuotas, datos.NombrePrograma.Trim(),
                datos.PermiteAcumulacion.Value);
        }
        catch (Exception error) when (error is ArgumentException or OverflowException)
        {
            throw PlanInvalido(error);
        }
    }

    private async Task ValidarPeriodoInstitucionalAsync(Guid periodoId,
        DateOnly inicioPlan, DateOnly finPlan, CancellationToken cancellationToken)
    {
        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/periodos-academicos/{periodoId}", _correlacion);
        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _plataforma.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException error)
        {
            throw PeriodoInvalido(error);
        }
        catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw PeriodoInvalido(error);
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
            catch (JsonException error)
            {
                throw PeriodoInvalido(error);
            }
            catch (HttpRequestException error)
            {
                throw PeriodoInvalido(error);
            }
            catch (TaskCanceledException error) when (!cancellationToken.IsCancellationRequested)
            {
                throw PeriodoInvalido(error);
            }
            if (periodo is null || periodo.PeriodoAcademicoId != periodoId
                || periodo.FechaInicio is null
                || periodo.FechaInicio == default(DateOnly)
                || periodo.FechaFin is null
                || periodo.FechaFin < periodo.FechaInicio
                || inicioPlan < periodo.FechaInicio
                || finPlan > periodo.FechaFin)
                throw PeriodoInvalido();
        }
    }

    private static DependenciaNoDisponibleException PlanInvalido(Exception? causa = null)
        => new("MS-PRG: plan de renovación", causa);

    private static DependenciaNoDisponibleException PeriodoInvalido(Exception? causa = null)
        => new("MS-PLT: periodo académico", causa);

    private sealed record RespuestaPlan(Guid? ProgramaBecaId,
        Guid? PeriodoAcademicoId, string? NombrePrograma,
        bool? PermiteAcumulacion, RespuestaCosto? CostoMatricula,
        RespuestaCobertura? PoliticaCobertura,
        RespuestaCondiciones? CondicionesPermanencia,
        bool? RequiereCompromisoFirmado, bool? RequiereNuevaFirma,
        string? UrlPlantillaCompromiso, string? Frecuencia,
        string? Destinatario, DateOnly? FechaInicio, DateOnly? FechaFin,
        List<RespuestaCuota?>? Cuotas);

    private sealed record RespuestaCosto(Guid? CostoMatriculaReferenciaId,
        Guid? PeriodoAcademicoId, decimal? MontoReferenciaMatricula,
        string? Moneda, int? NumeroVersion,
        DateOnly? FechaVigenciaDesde, DateOnly? FechaVigenciaHasta,
        string? Estado);

    private sealed record RespuestaCobertura(string? Modalidad,
        decimal? PorcentajeCobertura, decimal? MontoFijoPeriodo, string? Moneda);

    private sealed record RespuestaCondiciones(decimal? PromedioMinimoRenovacion,
        int? MateriasMinimasAprobadas, int? MaximoMateriasReprobadas,
        int? HorasServicioPorPeriodo, string? ConsecuenciaIncumplimiento);

    private sealed record RespuestaCuota(int? NumeroCuota,
        DateOnly? FechaProgramada, decimal? Monto);

    private sealed record RespuestaPeriodo(Guid? PeriodoAcademicoId,
        DateOnly? FechaInicio, DateOnly? FechaFin);
}
