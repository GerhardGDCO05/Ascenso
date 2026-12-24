using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.SeguimientoAcademico.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>
/// Consulta la fecha oficial de MS-PRG. La ruta y el acuse siguen siendo una
/// propuesta; el registro de dependencias lo habilita solo por configuración.
/// </summary>
public sealed class CalendarioAcademicoProgramaClient : ICalendarioAcademicoPrograma
{
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;

    public CalendarioAcademicoProgramaClient(HttpClient cliente, ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<DateOnly?> ObtenerFechaLimiteReporteAsync(Guid programaBecaId,
        Guid periodoAcademicoId, CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || periodoAcademicoId == Guid.Empty)
            throw new ArgumentException("El programa y el periodo son obligatorios.");

        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Get,
            $"internal/v1/programas/{programaBecaId}/periodos/{periodoAcademicoId}/calendario-academico",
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

            RespuestaCalendario? calendario;
            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                calendario = JsonSerializer.Deserialize<RespuestaCalendario>(cuerpo,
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

            if (calendario is null || calendario.ProgramaBecaId != programaBecaId
                || calendario.PeriodoAcademicoId != periodoAcademicoId
                || calendario.FechaLimiteReporteAcademico is null
                || calendario.FechaLimiteReporteAcademico == default(DateOnly)
                || calendario.Activo != true)
                throw Invalido();

            return calendario.FechaLimiteReporteAcademico.Value;
        }
    }

    private static DependenciaNoDisponibleException Invalido(Exception? causa = null)
        => new("MS-PRG: calendario académico", causa);

    private sealed record RespuestaCalendario(Guid? ProgramaBecaId,
        Guid? PeriodoAcademicoId, DateOnly? FechaLimiteReporteAcademico,
        bool? Activo);
}
