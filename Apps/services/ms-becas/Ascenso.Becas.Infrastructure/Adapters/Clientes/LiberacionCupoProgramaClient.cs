using System.Net;
using System.Text.Json;
using Ascenso.Becas.Application.Correlacion;
using Ascenso.Becas.Application.Excepciones;
using Ascenso.Becas.Application.Renovacion.Puertos;

namespace Ascenso.Becas.Infrastructure.Adapters.Clientes;

/// <summary>
/// Propone liberar un cupo ya ocupado al concluir la beca. No usa la ruta de
/// liberación de reservas pendientes y exige un acuse durable coincidente.
/// </summary>
public sealed class LiberacionCupoProgramaClient : ILiberacionCupoPrograma
{
    private const string MotivoConclusion = "CONCLUSION_RENOVACION";
    private readonly HttpClient _cliente;
    private readonly ICorrelacionContexto _correlacion;

    public LiberacionCupoProgramaClient(HttpClient cliente,
        ICorrelacionContexto correlacion)
    {
        _cliente = cliente ?? throw new ArgumentNullException(nameof(cliente));
        _correlacion = correlacion ?? throw new ArgumentNullException(nameof(correlacion));
    }

    public async Task<bool?> LiberarPorConclusionAsync(Guid programaBecaId,
        Guid becaId, Guid periodoVigenteId,
        Guid? reservaId = null, decimal? montoPendiente = null,
        CancellationToken cancellationToken = default)
    {
        if (programaBecaId == Guid.Empty || becaId == Guid.Empty
            || periodoVigenteId == Guid.Empty || reservaId == Guid.Empty
            || reservaId.HasValue != montoPendiente.HasValue || montoPendiente < 0m)
            throw new ArgumentException("La liberación del cupo ocupado está incompleta.");

        var clave = $"concluir-beca-{becaId}-{periodoVigenteId}";
        using var solicitud = SolicitudIntegracion.Crear(HttpMethod.Post,
            $"internal/v1/programas/{programaBecaId}/cupos/{becaId}/liberaciones",
            _correlacion);
        solicitud.Headers.TryAddWithoutValidation("Idempotency-Key", clave);
        solicitud.Content = reservaId is null
            ? SolicitudIntegracion.ContenidoJson(new
            {
                periodoAcademicoId = periodoVigenteId,
                motivo = MotivoConclusion
            })
            : SolicitudIntegracion.ContenidoJson(new
            {
                periodoAcademicoId = periodoVigenteId,
                motivo = MotivoConclusion,
                reservaId,
                montoPendiente
            });

        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _cliente.SendAsync(solicitud,
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (HttpRequestException excepcion)
        {
            throw NoDisponible(excepcion);
        }
        catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
        {
            throw NoDisponible(excepcion);
        }

        using (respuesta)
        {
            if (respuesta.StatusCode != HttpStatusCode.OK)
                throw NoDisponible();

            AcuseLiberacion? acuse;
            try
            {
                var cuerpo = await SolicitudIntegracion.LeerCuerpoAsync(respuesta,
                    cancellationToken);
                acuse = JsonSerializer.Deserialize<AcuseLiberacion>(cuerpo,
                    SolicitudIntegracion.OpcionesJson);
            }
            catch (JsonException excepcion)
            {
                throw NoDisponible(excepcion);
            }
            catch (HttpRequestException excepcion)
            {
                throw NoDisponible(excepcion);
            }
            catch (TaskCanceledException excepcion) when (!cancellationToken.IsCancellationRequested)
            {
                throw NoDisponible(excepcion);
            }

            if (acuse is null || acuse.LiberacionId is null
                || acuse.LiberacionId == Guid.Empty
                || acuse.ProgramaBecaId != programaBecaId
                || acuse.BecaId != becaId
                || acuse.PeriodoAcademicoId != periodoVigenteId
                || acuse.ReservaId != reservaId || acuse.MontoPendiente != montoPendiente
                || acuse.ClaveIdempotencia != clave
                || !string.Equals(acuse.Estado, "LIBERADO", StringComparison.Ordinal))
                throw NoDisponible();

            return true;
        }
    }

    private static DependenciaNoDisponibleException NoDisponible(Exception? causa = null)
        => new("MS-PRG: liberación de cupo ocupado", causa);

    private sealed record AcuseLiberacion(Guid? LiberacionId,
        Guid? ProgramaBecaId, Guid? BecaId, Guid? PeriodoAcademicoId,
        string? ClaveIdempotencia, string? Estado,
        Guid? ReservaId, decimal? MontoPendiente);
}
